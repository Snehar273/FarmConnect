using System.Text.Json;
using FarmConnect.OrderAPI.Data;
using FarmConnect.OrderAPI.Dtos;
using FarmConnect.OrderAPI.Models;
namespace FarmConnect.OrderAPI.Services;

public interface IOrderService
{
    Task<InternalOrderResult> CreateFromBidAsync(InternalCreateOrderDto dto, CancellationToken ct);
    Task<List<OrderDto>> GetBuyerOrdersAsync(string buyerId);
    Task<List<OrderDto>> GetFarmerOrdersAsync(string farmerId);
    Task<OrderDto> GetAsync(int id);
}

public class OrderService(OrderDbContext db) : IOrderService
{
    IQueryable<Order> Q() => db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.Logistics).ThenInclude(b => b.Partner);

    public async Task<List<OrderDto>> GetBuyerOrdersAsync(string id) =>
        (await Q().Where(o => o.BuyerId == id).OrderByDescending(o => o.CreatedAt).ToListAsync()).Select(o => Mapper.ToDto(o)).ToList();

    public async Task<List<OrderDto>> GetFarmerOrdersAsync(string id) =>
        (await Q().Where(o => o.FarmerId == id).OrderByDescending(o => o.CreatedAt).ToListAsync()).Select(o => Mapper.ToDto(o)).ToList();

    public async Task<OrderDto> GetAsync(int id)
    {
        var o = await Q().FirstOrDefaultAsync(x => x.Id == id);
        return o == null ? null : Mapper.ToDto(o);
    }

    static InternalOrderResult ToResult(Order o, bool existed) => new()
    {
        OrderId = o.Id, OrderNo = o.OrderNo, Status = o.Status.ToString(), TotalAmount = o.TotalAmount, AlreadyExisted = existed
    };

    Task<Order> FindByRef(string key, CancellationToken ct) => db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.ExternalRef == key, ct);

    // Creates an order that the farmer has already agreed to (accepted bid).
    // Idempotent: the same IdempotencyKey always returns the same order, never a second one.
    // Order + outbox event are saved in ONE transaction; the outbox processor then books transport.
    public async Task<InternalOrderResult> CreateFromBidAsync(InternalCreateOrderDto dto, CancellationToken ct)
    {
        var existing = await FindByRef(dto.IdempotencyKey, ct);
        if (existing != null) return ToResult(existing, true);

        var qty = Math.Round(dto.Quantity, 2);
        var price = Math.Round(dto.UnitPrice, 2);
        var order = new Order
        {
            OrderNo = "FC-" + Guid.NewGuid().ToString("N")[..8].ToUpper(),
            ExternalRef = dto.IdempotencyKey, BuyerId = dto.BuyerId, FarmerId = dto.FarmerId,
            Status = OrderStatus.Accepted,                         // the farmer already said yes by accepting the bid
            TotalAmount = Math.Round(qty * price, 2),              // always calculated on the server
            PickupLocation = dto.PickupLocation, DeliveryLocation = dto.DeliveryLocation,
            Items = { new OrderItem { ListingId = dto.ListingId, ProduceName = dto.ProduceName, Unit = dto.Unit, Quantity = qty, AgreedUnitPrice = price } }
        };
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.Orders.Add(order);
            await db.SaveChangesAsync(ct);
            db.OutboxEvents.Add(new OutboxEvent
            {
                EventId = Guid.NewGuid(), EventType = "OrderAccepted",
                Payload = JsonSerializer.Serialize(new OrderAcceptedEvent(order.Id, order.OrderNo))
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var again = await FindByRef(dto.IdempotencyKey, ct);   // a parallel retry won the race
            if (again != null) return ToResult(again, true);
            throw;
        }
        return ToResult(order, false);
    }
}
