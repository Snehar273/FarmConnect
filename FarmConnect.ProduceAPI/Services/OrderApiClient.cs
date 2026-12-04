namespace FarmConnect.ProduceAPI.Services;

public record OrderClientResult(bool Ok, string Error, InternalOrderResult Order);

public interface IOrderApiClient
{
    Task<OrderClientResult> CreateOrderAsync(InternalCreateOrderDto dto, CancellationToken ct);
}

// The ONLY way the Produce API talks to orders: an HTTP call to the Order API (never its database).
public class OrderApiClient(HttpClient http, ILogger<OrderApiClient> log) : IOrderApiClient
{
    public async Task<OrderClientResult> CreateOrderAsync(InternalCreateOrderDto dto, CancellationToken ct)
    {
        try
        {
            using var resp = await http.PostAsJsonAsync("api/orders/internal", dto, ct);
            if (resp.IsSuccessStatusCode)
            {
                var order = await resp.Content.ReadFromJsonAsync<InternalOrderResult>(cancellationToken: ct);
                if (order != null && order.OrderId > 0) return new(true, null, order);
                return new(false, "Order service returned an unexpected response.", null);
            }
            log.LogWarning("Order API rejected request: {Status} {Body}", (int)resp.StatusCode, await resp.Content.ReadAsStringAsync(ct));
            return new(false, $"Order service rejected the request (HTTP {(int)resp.StatusCode}).", null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            log.LogWarning("Order API unreachable: {Message}", ex.Message);
            return new(false, "Order service is unavailable. The bid was NOT accepted; please try again.", null);
        }
    }
}
