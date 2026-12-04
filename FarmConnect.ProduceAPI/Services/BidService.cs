using FarmConnect.ProduceAPI.Data;
using FarmConnect.ProduceAPI.Dtos;
using FarmConnect.ProduceAPI.Models;
namespace FarmConnect.ProduceAPI.Services;

public interface IBidService
{
    Task<Result<BidDto>> SubmitAsync(string buyerId, string buyerLocation, int listingId, SubmitBidDto dto);
    Task<Result<BidDto>> WithdrawAsync(string buyerId, int bidId);
    Task<Result<BidDto>> AcceptAsync(string farmerId, int bidId, CancellationToken ct);
    Task<Result<BidDto>> RejectAsync(string farmerId, int bidId);
    Task<List<BidDto>> GetBuyerBidsAsync(string buyerId);
    Task<List<BidDto>> GetFarmerBidsAsync(string farmerId, string status);
}

public class BidService(ProduceDbContext db, IOrderApiClient orderApi) : IBidService
{
    static string M(decimal v) => "₹" + v.ToString("0.##");
    static Result<BidDto> Fail(int s, string m) => Result<BidDto>.Fail(s, m);

    IQueryable<Bid> WithListing() => db.Bids.Include(b => b.Listing).ThenInclude(l => l.Produce);

    async Task<BidDto> LoadAsync(int id) => Mapper.ToDto(await WithListing().AsNoTracking().FirstAsync(b => b.BidId == id));

    // Pending bids whose listing closing time has passed become Expired.
    async Task ExpireDueAsync()
    {
        var now = DateTime.UtcNow;
        var closed = db.Listings.Where(l => l.BiddingEndAt != null && l.BiddingEndAt <= now).Select(l => l.Id);
        await db.Bids.Where(b => b.BidStatus == BidStatus.Pending && closed.Contains(b.ListingId))
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.BidStatus, BidStatus.Expired).SetProperty(b => b.UpdatedAt, now));
    }

    public async Task<Result<BidDto>> SubmitAsync(string buyerId, string buyerLocation, int listingId, SubmitBidDto dto)
    {
        await ExpireDueAsync();
        var l = await db.Listings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == listingId);
        if (l == null) return Fail(404, "Listing not found.");
        if (l.Status != ListingStatus.Active) return Fail(409, "This listing is not available.");
        if (!l.IsBiddingEnabled) return Fail(409, "This listing is not open for bids.");
        if (l.FarmerId == buyerId) return Fail(403, "You cannot bid on your own listing.");
        var now = DateTime.UtcNow;
        if (l.BiddingStartAt.HasValue && l.BiddingStartAt > now) return Fail(409, "Bidding has not started yet.");
        if (!l.BiddingEndAt.HasValue || l.BiddingEndAt <= now) return Fail(409, "Bidding has closed for this listing.");

        var min = Math.Max(l.StartingBidPrice ?? 0m, l.MinimumBidPrice ?? 0m);
        var amount = Math.Round(dto.BidAmount, 2);
        var qty = Math.Round(dto.RequestedQuantity, 2);
        if (amount < min) return Fail(400, $"Your bid must be at least {M(min)} per {l.Unit}.");
        if (amount > l.PricePerUnit * 10) return Fail(400, "That price looks too high. Please check it.");
        if (qty < l.MinOrderQty) return Fail(400, $"The smallest order is {l.MinOrderQty:0.##} {l.Unit}.");
        if (qty > l.QuantityAvailable) return Fail(400, $"Insufficient stock: only {l.QuantityAvailable:0.##} {l.Unit} is available.");
        if (await db.Bids.AnyAsync(b => b.ListingId == listingId && b.BuyerId == buyerId && b.BidStatus == BidStatus.Pending))
            return Fail(409, "You already have a pending bid on this listing. Withdraw it first.");

        var bid = new Bid
        {
            ListingId = listingId, BuyerId = buyerId, BidAmount = amount, RequestedQuantity = qty,
            DeliveryLocation = string.IsNullOrWhiteSpace(dto.DeliveryLocation) ? buyerLocation : dto.DeliveryLocation.Trim()
        };
        db.Bids.Add(bid);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Fail(409, "You already have a pending bid on this listing."); }
        return Result<BidDto>.Success(await LoadAsync(bid.BidId), 201);
    }

    public async Task<Result<BidDto>> WithdrawAsync(string buyerId, int bidId)
    {
        var bid = await db.Bids.AsNoTracking().FirstOrDefaultAsync(b => b.BidId == bidId);
        if (bid == null) return Fail(404, "Bid not found.");
        if (bid.BuyerId != buyerId) return Fail(403, "This is not your bid.");
        var n = await db.Bids.Where(b => b.BidId == bidId && b.BidStatus == BidStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.BidStatus, BidStatus.Withdrawn).SetProperty(b => b.UpdatedAt, DateTime.UtcNow));
        if (n == 0) return Fail(409, "This bid can no longer be withdrawn.");
        return Result<BidDto>.Success(await LoadAsync(bidId));
    }

    public async Task<Result<BidDto>> RejectAsync(string farmerId, int bidId)
    {
        var bid = await db.Bids.AsNoTracking().Include(b => b.Listing).FirstOrDefaultAsync(b => b.BidId == bidId);
        if (bid == null) return Fail(404, "Bid not found.");
        if (bid.Listing.FarmerId != farmerId) return Fail(403, "This bid is on another farmer's listing.");
        var n = await db.Bids.Where(b => b.BidId == bidId && b.BidStatus == BidStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.BidStatus, BidStatus.Rejected).SetProperty(b => b.UpdatedAt, DateTime.UtcNow));
        if (n == 0) return Fail(409, "This bid was already decided.");
        return Result<BidDto>.Success(await LoadAsync(bidId));
    }

    // ACCEPT = reserve stock + create order through the Order API + mark bid accepted, all-or-nothing:
    //  * stock reservation and the bid update live in ONE database transaction;
    //  * the Order API call happens inside it; if the call fails, the transaction rolls back
    //    (stock restored, bid still Pending);
    //  * the Order API call carries the idempotency key "bid-{id}", so a retry can never create a second order.
    public async Task<Result<BidDto>> AcceptAsync(string farmerId, int bidId, CancellationToken ct)
    {
        await ExpireDueAsync();
        var bid = await WithListing().AsNoTracking().FirstOrDefaultAsync(b => b.BidId == bidId, ct);
        if (bid == null) return Fail(404, "Bid not found.");
        var l = bid.Listing;
        if (l.FarmerId != farmerId) return Fail(403, "This bid is on another farmer's listing.");
        if (bid.BidStatus == BidStatus.Accepted && bid.OrderId.HasValue) return Result<BidDto>.Success(Mapper.ToDto(bid));   // safe retry
        if (bid.BidStatus != BidStatus.Pending) return Fail(409, $"This bid is already {bid.BidStatus.ToString().ToLower()}.");
        if (!l.IsBiddingEnabled || l.Status != ListingStatus.Active) return Fail(409, "Bidding is not open for this listing any more.");
        if (!l.BiddingEndAt.HasValue || l.BiddingEndAt <= DateTime.UtcNow) return Fail(409, "Bidding has closed, so this bid has expired.");
        if (bid.RequestedQuantity > l.QuantityAvailable) return Fail(409, "Insufficient stock for this bid.");

        var qty = bid.RequestedQuantity; var lid = l.Id; var id = bid.BidId;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var rows = await db.Listings
            .Where(x => x.Id == lid && x.Status == ListingStatus.Active && x.QuantityAvailable >= qty && x.MinOrderQty <= qty)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.QuantityAvailable, x => x.QuantityAvailable - qty), ct);
        if (rows == 0) { await tx.RollbackAsync(ct); return Fail(409, "Stock just changed. Please review the bid again."); }
        await db.Listings.Where(x => x.Id == lid && x.QuantityAvailable == 0)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ListingStatus.SoldOut), ct);

        var call = await orderApi.CreateOrderAsync(new InternalCreateOrderDto
        {
            IdempotencyKey = $"bid-{id}", BuyerId = bid.BuyerId, FarmerId = farmerId, ListingId = lid,
            ProduceName = l.Produce.Name + (string.IsNullOrEmpty(l.Variety) ? "" : " · " + l.Variety),
            Unit = l.Unit, Quantity = qty, UnitPrice = bid.BidAmount,
            PickupLocation = l.Location, DeliveryLocation = bid.DeliveryLocation
        }, ct);
        if (!call.Ok) { await tx.RollbackAsync(ct); return Fail(503, call.Error); }

        var orderId = call.Order.OrderId;
        var n = await db.Bids.Where(b => b.BidId == id && b.BidStatus == BidStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.BidStatus, BidStatus.Accepted)
                                      .SetProperty(b => b.OrderId, (int?)orderId)
                                      .SetProperty(b => b.UpdatedAt, DateTime.UtcNow), ct);
        if (n != 1) { await tx.RollbackAsync(ct); return Fail(409, "This bid was already decided."); }
        await tx.CommitAsync(ct);
        return Result<BidDto>.Success(await LoadAsync(id));
    }

    public async Task<List<BidDto>> GetBuyerBidsAsync(string buyerId)
    {
        await ExpireDueAsync();
        var list = await WithListing().AsNoTracking().Where(b => b.BuyerId == buyerId).OrderByDescending(b => b.CreatedAt).ToListAsync();
        return list.Select(x => Mapper.ToDto(x)).ToList();
    }

    public async Task<List<BidDto>> GetFarmerBidsAsync(string farmerId, string status)
    {
        await ExpireDueAsync();
        var q = WithListing().AsNoTracking().Where(b => b.Listing.FarmerId == farmerId);
        if (Enum.TryParse<BidStatus>(status, true, out var st)) q = q.Where(b => b.BidStatus == st);
        var list = await q.OrderByDescending(b => b.CreatedAt).ToListAsync();
        return list.Select(x => Mapper.ToDto(x)).ToList();
    }
}
