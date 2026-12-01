namespace FarmConnect.ViewComponents;

public class BidPanelViewComponent(IOptionsMonitor<BiddingOptions> opts, ApplicationDbContext db, UserManager<ApplicationUser> um) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(Listing listing)
    {
        if (!opts.CurrentValue.Enabled || !listing.IsBiddingEnabled || listing.Status != ListingStatus.Active || !listing.BiddingEndAt.HasValue || listing.BiddingEndAt <= DateTime.UtcNow)
            return Content(string.Empty);
        var uid = um.GetUserId(UserClaimsPrincipal);
        var vm = new BidPanelVm
        {
            Listing = listing, Auth = UserClaimsPrincipal.Identity?.IsAuthenticated == true,
            IsBuyer = UserClaimsPrincipal.IsInRole("Buyer"), IsOwner = uid != null && listing.FarmerId == uid,
            NotStarted = listing.BiddingStartAt.HasValue && listing.BiddingStartAt > DateTime.UtcNow,
            MinBid = Math.Max(listing.StartingBidPrice ?? 0m, listing.MinimumBidPrice ?? 0m),
            Pending = await db.Bids.CountAsync(b => b.ListingId == listing.Id && b.BidStatus == BidStatus.Pending)   // only a count: other buyers' offers stay private
        };
        if (vm.IsBuyer) vm.Mine = await db.Bids.AsNoTracking().FirstOrDefaultAsync(b => b.ListingId == listing.Id && b.BuyerId == uid && b.BidStatus == BidStatus.Pending);
        return View(vm);
    }
}