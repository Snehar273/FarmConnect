using System.Text.Json;
namespace FarmConnect.Services;

public class OrderService(ApplicationDbContext db) : IOrderService
{
    const int ReplyHours = 24, AutoConfirmDays = 3;

    IQueryable<Order> Q() => db.Orders.Include(o => o.Items).Include(o => o.Buyer).Include(o => o.Farmer).Include(o => o.Logistics).ThenInclude(b => b.Partner);
    public Task<List<Order>> GetBuyerOrdersAsync(string id) => Q().Where(o => o.BuyerId == id).OrderByDescending(o => o.CreatedAt).ToListAsync();
    public Task<List<Order>> GetFarmerOrdersAsync(string id) => Q().Where(o => o.FarmerId == id).OrderByDescending(o => o.CreatedAt).ToListAsync();
    public Task<List<Order>> GetAllOrdersAsync() => Q().OrderByDescending(o => o.CreatedAt).ToListAsync();

    void Note(string userId, string msg) { if (userId != null) db.Notifications.Add(new Notification { UserId = userId, Message = msg.Length > 290 ? msg[..290] : msg, Link = "/Orders" }); }
    static string Ev(Order o) { var it = o.Items.First(); return JsonSerializer.Serialize(new OrderPlacedEvent(o.Id, o.OrderNo, it.ListingId, it.Quantity, it.Unit)); }

    async Task ReleaseAsync(Order o, string bookingNote)   // stock goes back on sale, transport (if any) is cancelled
    {
        foreach (var it in o.Items)
        {
            var lid = it.ListingId; var qty = it.Quantity;
            await db.Listings.Where(x => x.Id == lid).ExecuteUpdateAsync(s => s.SetProperty(x => x.QuantityAvailable, x => x.QuantityAvailable + qty));
            await db.Listings.Where(x => x.Id == lid && x.Status == ListingStatus.SoldOut && x.QuantityAvailable > 0).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ListingStatus.Active));
        }
        var oid = o.Id;
        await db.LogisticsBookings.Where(b => b.OrderId == oid && b.BookingStatus != BookingStatus.Delivered && b.BookingStatus != BookingStatus.Cancelled)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.BookingStatus, BookingStatus.Cancelled).SetProperty(b => b.UpdatedAt, DateTime.Now).SetProperty(b => b.Note, bookingNote));
    }

    async Task SellAsync(Order o)   // goods received: counts as sold, transport delivered
    {
        foreach (var it in o.Items) { var lid = it.ListingId; var qty = it.Quantity; await db.Listings.Where(x => x.Id == lid).ExecuteUpdateAsync(s => s.SetProperty(x => x.QuantitySold, x => x.QuantitySold + qty)); }
        var oid = o.Id;
        await db.LogisticsBookings.Where(b => b.OrderId == oid && b.BookingStatus != BookingStatus.Cancelled)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.BookingStatus, BookingStatus.Delivered).SetProperty(b => b.UpdatedAt, DateTime.Now));
    }

    public Task<OrderResult> PlaceOrderAsync(string buyerId, int listingId, decimal quantity) => Core(buyerId, listingId, quantity, null, null);
    public Task<OrderResult> PlaceBidOrderAsync(string buyerId, int listingId, decimal quantity, decimal agreedPrice, Func<Order, Task<bool>> claim) => Core(buyerId, listingId, quantity, agreedPrice, claim);

    async Task<OrderResult> Core(string buyerId, int listingId, decimal quantity, decimal? bidPrice, Func<Order, Task<bool>> claim)
    {
        OrderResult Fail(string m) => new(false, m, null);
        var l = await db.Listings.AsNoTracking().Include(x => x.Produce).FirstOrDefaultAsync(x => x.Id == listingId);
        if (l == null) return Fail("Listing not found.");
        if (l.Status != ListingStatus.Active) return Fail("This listing is no longer available.");
        if (quantity <= 0) return Fail("Enter a quantity greater than zero.");
        if (quantity < l.MinOrderQty) return Fail($"The smallest order is {l.MinOrderQty:0.##} {l.Unit}.");
        if (quantity > l.QuantityAvailable) return Fail($"Only {l.QuantityAvailable:0.##} {l.Unit} is available.");

        var isBid = bidPrice.HasValue; var price = isBid ? bidPrice.Value : l.PricePerUnit;
        await using var tx = await db.Database.BeginTransactionAsync();
        var q = db.Listings.Where(x => x.Id == listingId && x.Status == ListingStatus.Active && x.QuantityAvailable >= quantity && x.MinOrderQty <= quantity);
        if (!isBid) q = q.Where(x => x.PricePerUnit == price);
        var rows = await q.ExecuteUpdateAsync(s => s.SetProperty(x => x.QuantityAvailable, x => x.QuantityAvailable - quantity));
        if (rows == 0) { await tx.RollbackAsync(); return Fail("Stock or price just changed. Please try again."); }
        await db.Listings.Where(x => x.Id == listingId && x.QuantityAvailable == 0).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ListingStatus.SoldOut));

        var order = new Order
        {
            OrderNo = "FC-" + Guid.NewGuid().ToString("N")[..8].ToUpper(), BuyerId = buyerId, FarmerId = l.FarmerId, TotalAmount = quantity * price,
            Status = isBid ? OrderStatus.Accepted : OrderStatus.Placed,   // an accepted offer means the farmer already said yes
            Items = { new OrderItem { ListingId = l.Id, ProduceName = l.Produce.Name + (string.IsNullOrEmpty(l.Variety) ? "" : " · " + l.Variety), Unit = l.Unit, Quantity = quantity, AgreedUnitPrice = price } }
        };
        db.Orders.Add(order); await db.SaveChangesAsync();
        // normal order: tell the farmer to decide. Accepted offer: transport starts right away.
        db.OutboxEvents.Add(new OutboxEvent { EventId = Guid.NewGuid(), EventType = isBid ? "OrderAccepted" : "OrderPlaced", Payload = Ev(order) });
        if (!isBid) Note(l.FarmerId, $"New order {order.OrderNo}: {quantity:0.##} {l.Unit} of {l.Produce.Name}. Please accept or decline within {ReplyHours} hours.");
        await db.SaveChangesAsync();
        if (claim != null && !await claim(order)) { await tx.RollbackAsync(); return Fail("This bid was already decided or is no longer available."); }
        await tx.CommitAsync();
        return new(true, null, order);
    }

    public async Task<StatusResult> UpdateStatusAsync(int id, string userId, bool farmer, OrderStatus status, string reason = null)
    {
        var o = await db.Orders.Include(x => x.Items).Include(x => x.Logistics).Include(x => x.Buyer).Include(x => x.Farmer)
            .FirstOrDefaultAsync(x => x.Id == id && (farmer ? x.FarmerId == userId : x.BuyerId == userId));
        if (o == null) return new(false, true, null);
        var b = o.Logistics;
        var shipped = b != null && (b.BookingStatus == BookingStatus.PickedUp || b.BookingStatus == BookingStatus.InTransit || b.BookingStatus == BookingStatus.Delivered);
        var ok = farmer
            ? (o.Status == OrderStatus.Placed && (status == OrderStatus.Accepted || status == OrderStatus.Rejected)) || (o.Status == OrderStatus.Accepted && status == OrderStatus.Cancelled && !shipped)
            : (o.Status == OrderStatus.Placed && status == OrderStatus.Cancelled) || (o.Status == OrderStatus.Accepted && status == OrderStatus.Completed && shipped);
        if (!ok) return new(false, false, "That change is not allowed right now.");
        reason = (reason ?? "").Trim(); if (reason.Length > 280) reason = reason[..280];
        if (farmer && (status == OrderStatus.Rejected || status == OrderStatus.Cancelled) && reason == "") return new(false, false, "Please choose a reason so the buyer understands.");

        await using var tx = await db.Database.BeginTransactionAsync();
        if (status == OrderStatus.Rejected || status == OrderStatus.Cancelled) await ReleaseAsync(o, "Order " + status.ToString().ToLower() + ".");
        else if (status == OrderStatus.Completed) await SellAsync(o);
        o.Status = status; o.StatusNote = reason == "" ? null : reason;
        if (status == OrderStatus.Completed) o.CompletedAt = DateTime.Now;
        string no = o.OrderNo, fn = o.Farmer.FullName, bn = o.Buyer.FullName, why = reason == "" ? "" : " Reason: " + reason;
        if (status == OrderStatus.Accepted)
        {
            db.OutboxEvents.Add(new OutboxEvent { EventId = Guid.NewGuid(), EventType = "OrderAccepted", Payload = Ev(o) });   // this is what starts transport
            Note(o.BuyerId, $"{fn} accepted your order {no}. Transport is being arranged.");
        }
        else if (status == OrderStatus.Rejected) Note(o.BuyerId, $"{fn} declined order {no}.{why} Nothing is due. You can order from another farmer.");
        else if (status == OrderStatus.Cancelled) Note(farmer ? o.BuyerId : o.FarmerId, farmer ? $"{fn} cancelled order {no}.{why}" : $"{bn} cancelled order {no}.");
        else if (status == OrderStatus.Completed) Note(o.FarmerId, $"{bn} confirmed receiving order {no}. It now counts in your earnings.");
        await db.SaveChangesAsync(); await tx.CommitAsync();
        return new(true, false, status == OrderStatus.Accepted ? "Order accepted. Transport is being arranged." : $"Order {no}: {UiText.Status(status).ToLower()}.");
    }

    public async Task<StatusResult> HandoverAsync(int id, string farmerId)
    {
        var o = await db.Orders.Include(x => x.Logistics).FirstOrDefaultAsync(x => x.Id == id && x.FarmerId == farmerId);
        if (o == null) return new(false, true, null);
        if (o.Status != OrderStatus.Accepted) return new(false, false, "Only confirmed orders can be handed over.");
        if (o.Logistics == null || o.Logistics.BookingStatus != BookingStatus.Assigned) return new(false, false, "Transport is not ready yet. Please wait, or choose “I will deliver myself”.");
        o.Logistics.BookingStatus = BookingStatus.PickedUp; o.Logistics.UpdatedAt = DateTime.Now;
        Note(o.BuyerId, $"Your order {o.OrderNo} is on the way. When it arrives, open My orders and press “I received the goods”.");
        await db.SaveChangesAsync();
        return new(true, false, "Marked as handed over. The buyer can see it is on the way.");
    }

    public async Task<int> ExpireStaleAsync()   // nothing waits forever
    {
        int n = 0;
        var cut = DateTime.Now.AddHours(-ReplyHours);
        var stale = await db.Orders.Include(o => o.Items).Where(o => o.Status == OrderStatus.Placed && o.CreatedAt <= cut).ToListAsync();
        foreach (var o in stale)
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var id = o.Id;
            var rows = await db.Orders.Where(x => x.Id == id && x.Status == OrderStatus.Placed)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, OrderStatus.Expired).SetProperty(x => x.StatusNote, "The farmer did not reply within 24 hours."));
            if (rows == 1)
            {
                await ReleaseAsync(o, "Order expired.");
                Note(o.BuyerId, $"Order {o.OrderNo} was closed because the farmer did not reply in {ReplyHours} hours. Nothing is due.");
                Note(o.FarmerId, $"Order {o.OrderNo} expired because it was not answered in {ReplyHours} hours.");
                await db.SaveChangesAsync(); n++;
            }
            await tx.CommitAsync();
        }
        var cut2 = DateTime.Now.AddDays(-AutoConfirmDays);
        var shipped = await db.Orders.Include(o => o.Items).Include(o => o.Logistics)
            .Where(o => o.Status == OrderStatus.Accepted && o.Logistics != null && o.Logistics.BookingStatus == BookingStatus.PickedUp && o.Logistics.UpdatedAt <= cut2).ToListAsync();
        foreach (var o in shipped)
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var id = o.Id;
            var rows = await db.Orders.Where(x => x.Id == id && x.Status == OrderStatus.Accepted)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, OrderStatus.Completed).SetProperty(x => x.CompletedAt, DateTime.Now).SetProperty(x => x.StatusNote, "Confirmed automatically 3 days after handover."));
            if (rows == 1)
            {
                await SellAsync(o);
                Note(o.FarmerId, $"Order {o.OrderNo} was confirmed automatically. It now counts in your earnings.");
                Note(o.BuyerId, $"Order {o.OrderNo} was marked completed automatically 3 days after handover.");
                await db.SaveChangesAsync(); n++;
            }
            await tx.CommitAsync();
        }
        return n;
    }
}