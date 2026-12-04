using System.Text.Json;
using FarmConnect.OrderAPI.Data;
using FarmConnect.OrderAPI.Models;
using FarmConnect.OrderAPI.Services;
namespace FarmConnect.OrderAPI.Background;

public interface IEventHandler
{
    string EventType { get; }
    Task HandleAsync(OutboxEvent e, CancellationToken ct);
}

// Transport is booked only after an order is accepted.
public class OrderAcceptedHandler(ILogisticsService logistics) : IEventHandler
{
    public string EventType => "OrderAccepted";
    public async Task HandleAsync(OutboxEvent e, CancellationToken ct)
    {
        var ev = JsonSerializer.Deserialize<OrderAcceptedEvent>(e.Payload) ?? throw new InvalidOperationException("Invalid OrderAccepted payload.");
        await logistics.BookForOrderAsync(ev.OrderId, ct);
    }
}

// Same pattern as the MVC app: claim events atomically, retry up to 5 times, recover from crashes.
public class OutboxProcessor(IServiceScopeFactory sf, ILogger<OutboxProcessor> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            using var s = sf.CreateScope();
            var d = s.ServiceProvider.GetRequiredService<OrderDbContext>();
            await d.OutboxEvents.Where(x => x.Status == OutboxStatus.Processing)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, OutboxStatus.Pending), ct);   // crash recovery
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning(ex, "Outbox recovery skipped"); }

        while (!ct.IsCancellationRequested)
        {
            try { if (await RunOnce(ct) == 0) await Task.Delay(2000, ct); }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { log.LogError(ex, "Outbox loop failed"); await Task.Delay(5000, ct); }
        }
    }

    async Task<int> RunOnce(CancellationToken ct)
    {
        using var scope = sf.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        var handlers = scope.ServiceProvider.GetServices<IEventHandler>().ToDictionary(h => h.EventType);
        var batch = await db.OutboxEvents.Where(x => x.Status == OutboxStatus.Pending).OrderBy(x => x.CreatedAt).Take(20).ToListAsync(ct);
        int done = 0;
        foreach (var ev in batch)
        {
            var id = ev.EventId;
            var claimed = await db.OutboxEvents.Where(x => x.EventId == id && x.Status == OutboxStatus.Pending)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, OutboxStatus.Processing), ct);
            if (claimed == 0) continue;
            try
            {
                if (!handlers.TryGetValue(ev.EventType, out var handler)) throw new InvalidOperationException("No handler for " + ev.EventType);
                await handler.HandleAsync(ev, ct);
                await db.OutboxEvents.Where(x => x.EventId == id)
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, OutboxStatus.Processed).SetProperty(x => x.ProcessedAt, DateTime.UtcNow).SetProperty(x => x.ErrorMessage, (string)null), ct);
                done++;
            }
            catch (Exception ex)
            {
                var retry = ev.RetryCount + 1;
                var st = retry >= 5 ? OutboxStatus.Failed : OutboxStatus.Pending;
                var msg = ex.Message.Length > 450 ? ex.Message[..450] : ex.Message;
                log.LogWarning("Outbox event {Id} failed (try {R}): {M}", id, retry, msg);
                await db.OutboxEvents.Where(x => x.EventId == id)
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, st).SetProperty(x => x.RetryCount, retry).SetProperty(x => x.ErrorMessage, msg), ct);
            }
        }
        return done;
    }
}
