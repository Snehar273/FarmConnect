namespace FarmConnect.Services;

public record BidResult(bool Ok, string Message);
public record BidBoard(List<Listing> Listings, List<Bid> Bids);

public interface IBidService
{
    bool Enabled { get; }
    Task<BidResult> SubmitAsync(string buyerId, int listingId, decimal amount, decimal qty);
    Task<BidResult> WithdrawAsync(string buyerId, int bidId);
    Task<BidResult> AcceptAsync(string farmerId, int bidId);
    Task<BidResult> RejectAsync(string farmerId, int bidId);
    Task<BidResult> SaveSetupAsync(string farmerId, int listingId, BidSetupVm vm);
    Task<BidResult> CloseAsync(string farmerId, int listingId);
    Task<Listing> GetOwnListingAsync(string farmerId, int listingId);
    Task<List<Bid>> GetBuyerBidsAsync(string buyerId);
    Task<BidBoard> GetBoardAsync(string farmerId);
}

public class BidService(ApplicationDbContext db, IOrderService orders, IOptionsMonitor<BiddingOptions> opts) : IBidService
{
    public bool Enabled => opts.CurrentValue.Enabled;
    static BidResult No(string m) => new(false, m);
    static BidResult Yes(string m) => new(true, m);
    static string M(decimal v) => "₹" + v.ToString("0.##");
    void Note(string userId, string msg, string link) => db.Notifications.Add(new Notification { UserId = userId, Message = msg.Length > 290 ? msg[..290] : msg, Link = link });
    void Audit(string actor, string action, int id, string details) => db.AuditLogs.Add(new AuditLog { ActorId = actor, Action = action, Entity = "Bid", EntityId = id.ToString(), Details = details });

    // pending bids whose listing closing time passed become Expired (race-safe, buyer is told)
    async Task ExpireDueAsync()
    {
        var now = DateTime.UtcNow;
        var due = await db.Bids.Include(b => b.Listing).ThenInclude(l => l.Produce)
            .Where(b => b.BidStatus == BidStatus.Pending && b.Listing.BiddingEndAt != null && b.Listing.BiddingEndAt <= now).ToListAsync();
        foreach (var b in due)
        {
            var id = b.BidId;
            var n = await db.Bids.Where(x => x.BidId == id && x.BidStatus == BidStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.BidStatus, BidStatus.Expired).SetProperty(x => x.UpdatedAt, now));
            if (n == 1) { Note(b.BuyerId, $"Your bid on {b.Listing.Produce.Name} expired because bidding closed.", "/Bids/Mine"); Audit(null, "BidExpired", id, "closing time passed"); }
        }
        if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync();
    }

    async Task CancelPendingAsync(Listing l, string reason, string actor)
    {
        var pend = await db.Bids.Where(b => b.ListingId == l.Id && b.BidStatus == BidStatus.Pending).ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var b in pend)
        {
            var id = b.BidId;
            var n = await db.Bids.Where(x => x.BidId == id && x.BidStatus == BidStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.BidStatus, BidStatus.Cancelled).SetProperty(x => x.UpdatedAt, now));
            if (n == 1) { Note(b.BuyerId, $"Your bid on {l.Produce.Name} was cancelled: {reason}.", "/Bids/Mine"); Audit(actor, "BidCancelled", id, reason); }
        }
    }

    public async Task<BidResult> SubmitAsync(string buyerId, int listingId, decimal amount, decimal qty)
    {
        if (!Enabled) return No("Bidding is switched off right now.");
        await ExpireDueAsync();
        var l = await db.Listings.AsNoTracking().Include(x => x.Produce).FirstOrDefaultAsync(x => x.Id == listingId);
        if (l == null || l.Status != ListingStatus.Active) return No("This listing is not available.");
        if (!l.IsBiddingEnabled) return No("This listing is not open for bids. You can still buy it at the listed price.");
        if (l.FarmerId == buyerId) return No("You cannot bid on your own listing.");
        var now = DateTime.UtcNow;
        if (l.BiddingStartAt.HasValue && l.BiddingStartAt > now) return No("Bidding has not started yet.");
        if (!l.BiddingEndAt.HasValue || l.BiddingEndAt <= now) return No("Bidding has closed for this listing.");
        var min = Math.Max(l.StartingBidPrice ?? 0m, l.MinimumBidPrice ?? 0m);
        amount = Math.Round(amount, 2); qty = Math.Round(qty, 2);
        if (amount <= 0) return No("Enter a bid price above zero.");
        if (amount < min) return No($"Your bid must be at least {M(min)} per {l.Unit}.");
        if (amount > l.PricePerUnit * 10) return No("That price looks too high. Please check it.");
        if (qty <= 0) return No("Enter a quantity above zero.");
        if (qty < l.MinOrderQty) return No($"The smallest order is {l.MinOrderQty:0.##} {l.Unit}.");
        if (qty > l.QuantityAvailable) return No($"Only {l.QuantityAvailable:0.##} {l.Unit} is available.");
        if (await db.Bids.AnyAsync(b => b.ListingId == listingId && b.BuyerId == buyerId && b.BidStatus == BidStatus.Pending))
            return No("You already have a waiting bid on this listing. Withdraw it first to send a new one.");

        var bid = new Bid { ListingId = listingId, BuyerId = buyerId, BidAmount = amount, RequestedQuantity = qty };
        db.Bids.Add(bid);
        Note(l.FarmerId, $"New bid on {l.Produce.Name}: {M(amount)} per {l.Unit} for {qty:0.##} {l.Unit}.", "/Bids/Manage");
        Audit(buyerId, "BidPlaced", 0, $"listing {listingId}, {M(amount)} x {qty:0.##}");
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return No("You already have a waiting bid on this listing."); }
        return Yes($"Bid sent: {M(amount)} per {l.Unit} for {qty:0.##} {l.Unit}. We will tell you when the farmer decides.");
    }

    public async Task<BidResult> WithdrawAsync(string buyerId, int bidId)
    {
        var n = await db.Bids.Where(b => b.BidId == bidId && b.BuyerId == buyerId && b.BidStatus == BidStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.BidStatus, BidStatus.Withdrawn).SetProperty(b => b.UpdatedAt, DateTime.UtcNow));
        if (n == 0) return No("This bid can no longer be withdrawn.");
        Audit(buyerId, "BidWithdrawn", bidId, ""); await db.SaveChangesAsync();
        return Yes("Your bid was withdrawn.");
    }

    public async Task<BidResult> AcceptAsync(string farmerId, int bidId)
    {
        if (!Enabled) return No("Bidding is switched off right now.");
        await ExpireDueAsync();
        var bid = await db.Bids.Include(b => b.Listing).ThenInclude(l => l.Produce).FirstOrDefaultAsync(b => b.BidId == bidId);
        if (bid == null || bid.Listing.FarmerId != farmerId) return No("Bid not found.");   // same answer for "not yours" (no information leak)
        if (bid.BidStatus != BidStatus.Pending) return No($"This bid is already {bid.BidStatus.ToString().ToLower()}.");
        var l = bid.Listing;
        if (!l.IsBiddingEnabled || l.Status != ListingStatus.Active) return No("Bidding is not open for this listing any more.");
        if (!l.BiddingEndAt.HasValue || l.BiddingEndAt <= DateTime.UtcNow) return No("Bidding has closed, so this bid has expired.");
        if (bid.RequestedQuantity > l.QuantityAvailable) return No("There is not enough stock left for this bid.");

        var id = bid.BidId; var buyer = bid.BuyerId; var price = bid.BidAmount; var qty = bid.RequestedQuantity; var name = l.Produce.Name;
        var res = await orders.PlaceBidOrderAsync(buyer, l.Id, qty, price, async order =>
        {
            var rows = await db.Bids.Where(b => b.BidId == id && b.BidStatus == BidStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.BidStatus, BidStatus.Accepted).SetProperty(b => b.OrderId, (int?)order.Id).SetProperty(b => b.UpdatedAt, DateTime.UtcNow));
            if (rows != 1) return false;
            Audit(farmerId, "BidAccepted", id, $"order {order.OrderNo}, {M(price)} x {qty:0.##}");
            Note(buyer, $"Good news! Your bid on {name} was accepted. Order {order.OrderNo} was created.", "/Orders");
            await db.SaveChangesAsync();
            return true;
        });
        return res.Success ? Yes($"Bid accepted. Order {res.Order.OrderNo} was created at {M(price)} and transport is being arranged.") : No(res.Error);
    }

    public async Task<BidResult> RejectAsync(string farmerId, int bidId)
    {
        if (!Enabled) return No("Bidding is switched off right now.");
        var bid = await db.Bids.Include(b => b.Listing).ThenInclude(l => l.Produce).FirstOrDefaultAsync(b => b.BidId == bidId);
        if (bid == null || bid.Listing.FarmerId != farmerId) return No("Bid not found.");
        var n = await db.Bids.Where(b => b.BidId == bidId && b.BidStatus == BidStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.BidStatus, BidStatus.Rejected).SetProperty(b => b.UpdatedAt, DateTime.UtcNow));
        if (n == 0) return No("This bid was already decided.");
        Note(bid.BuyerId, $"Your bid on {bid.Listing.Produce.Name} was not accepted. You can still bid again or buy at the listed price.", "/Bids/Mine");
        Audit(farmerId, "BidRejected", bidId, ""); await db.SaveChangesAsync();
        return Yes("Bid rejected. The buyer has been told.");
    }

    public Task<Listing> GetOwnListingAsync(string farmerId, int listingId) =>
        db.Listings.Include(l => l.Produce).FirstOrDefaultAsync(l => l.Id == listingId && l.FarmerId == farmerId);

    public async Task<BidResult> SaveSetupAsync(string farmerId, int listingId, BidSetupVm v)
    {
        var l = await GetOwnListingAsync(farmerId, listingId);
        if (l == null) return No("Listing not found.");
        if (!v.IsBiddingEnabled)
        {
            await CancelPendingAsync(l, "the farmer turned bidding off", farmerId);
            l.IsBiddingEnabled = false; Audit(farmerId, "BiddingOff", 0, $"listing {listingId}");
            await db.SaveChangesAsync(); return Yes("Bidding is now off for this listing. Waiting bids were cancelled.");
        }
        if (!Enabled) return No("Bidding is switched off by the administrator, so it cannot be turned on.");
        if (l.Status != ListingStatus.Active) return No("Only active listings can accept bids.");
        if (!v.StartingBidPrice.HasValue || v.StartingBidPrice <= 0) return No("Enter a starting bid price.");
        if (v.MinimumBidPrice.HasValue && v.MinimumBidPrice < v.StartingBidPrice) return No("The minimum acceptable bid cannot be lower than the starting bid.");
        var start = Tz.ToUtc(v.BiddingStartAt) ?? DateTime.UtcNow; var end = Tz.ToUtc(v.BiddingEndAt);
        if (end == null || end <= DateTime.UtcNow.AddMinutes(4)) return No("Choose a closing time at least 5 minutes from now.");
        if (end <= start) return No("The closing time must be after the start time.");
        if (end > DateTime.UtcNow.AddDays(30)) return No("Bidding can stay open for 30 days at most.");
        l.IsBiddingEnabled = true; l.StartingBidPrice = Math.Round(v.StartingBidPrice.Value, 2);
        l.MinimumBidPrice = v.MinimumBidPrice.HasValue ? Math.Round(v.MinimumBidPrice.Value, 2) : null;
        l.BiddingStartAt = start; l.BiddingEndAt = end;
        Audit(farmerId, "BiddingOn", 0, $"listing {listingId}, start price {M(l.StartingBidPrice.Value)}");
        await db.SaveChangesAsync();
        return Yes("Bidding is open. Buyers can now send offers until the closing time.");
    }

    public async Task<BidResult> CloseAsync(string farmerId, int listingId)
    {
        var l = await GetOwnListingAsync(farmerId, listingId);
        if (l == null) return No("Listing not found.");
        await CancelPendingAsync(l, "the farmer closed bidding", farmerId);
        l.IsBiddingEnabled = false; Audit(farmerId, "BiddingClosed", 0, $"listing {listingId}");
        await db.SaveChangesAsync();
        return Yes("Bidding closed. Waiting bids were cancelled and buyers were told.");
    }

    public async Task<List<Bid>> GetBuyerBidsAsync(string buyerId)
    {
        await ExpireDueAsync();
        return await db.Bids.AsNoTracking().Include(b => b.Listing).ThenInclude(l => l.Produce).Include(b => b.Order)
            .Where(b => b.BuyerId == buyerId).OrderByDescending(b => b.CreatedAt).ToListAsync();
    }

    public async Task<BidBoard> GetBoardAsync(string farmerId)
    {
        await ExpireDueAsync();
        var ls = await db.Listings.AsNoTracking().Include(l => l.Produce).Where(l => l.FarmerId == farmerId && (l.Status == ListingStatus.Active || l.IsBiddingEnabled)).OrderByDescending(l => l.CreatedAt).ToListAsync();
        var ids = ls.Select(l => l.Id).ToList();
        var bs = await db.Bids.AsNoTracking().Include(b => b.Buyer).Where(b => ids.Contains(b.ListingId)).OrderByDescending(b => b.CreatedAt).ToListAsync();
        return new BidBoard(ls, bs);
    }
}