using System.Text.Json;
namespace FarmConnect.Controllers;

[Authorize]
public class DashboardController(IFarmerService farmers, IOrderService orders, IProduceService produce, ApplicationDbContext db, IOptionsMonitor<BiddingOptions> bid, UserManager<ApplicationUser> um) : Controller
{
    public IActionResult Index() =>
        User.IsInRole("Admin") ? RedirectToAction("Index", "Admin") :
        User.IsInRole("Farmer") ? RedirectToAction(nameof(Farmer)) : RedirectToAction(nameof(Buyer));

    static List<DateTime> Days(int n) => Enumerable.Range(0, n).Select(i => DateTime.Today.AddDays(i - (n - 1))).ToList();
    static bool Shipped(Order o) => o.Logistics != null && (o.Logistics.BookingStatus == BookingStatus.PickedUp || o.Logistics.BookingStatus == BookingStatus.InTransit || o.Logistics.BookingStatus == BookingStatus.Delivered);

    [Authorize(Roles = "Farmer")]
    public async Task<IActionResult> Farmer()
    {
        await orders.ExpireStaleAsync();
        var uid = um.GetUserId(User);
        var d = await farmers.GetDashboardAsync(uid);
        var os = await farmers.GetFarmerOrdersAsync(uid);
        var ls = await farmers.GetFarmerListingsAsync(uid);
        var days = Days(7);
        var sales = days.Select(x => os.Where(o => o.Status == OrderStatus.Completed && o.CompletedAt.HasValue && o.CompletedAt.Value.Date == x).Sum(o => o.TotalAmount)).ToList();
        var placed = days.Select(x => os.Count(o => o.CreatedAt.Date == x)).ToList();
        var st = os.GroupBy(o => o.Status).Select(g => new { k = g.Key.ToString(), n = g.Count() }).ToList();
        ViewBag.Active = d.Active; ViewBag.Pending = d.Pending; ViewBag.Completed = d.Completed; ViewBag.Sales = d.Sales;
        ViewBag.Total = os.Count; ViewBag.Rate = os.Count == 0 ? 0 : (int)Math.Round(100.0 * d.Completed / os.Count); ViewBag.Week = sales.Sum();
        ViewBag.Dash = JsonSerializer.Serialize(new { labels = days.Select(x => x.ToString("dd MMM")), sales, placed, status = new { labels = st.Select(x => x.k), data = st.Select(x => x.n) } });
        ViewBag.ToReview = os.Where(o => o.Status == OrderStatus.Placed).Take(5).ToList();
        ViewBag.Recent = os.Take(6).ToList(); ViewBag.Stock = ls.Take(6).ToList();

        var next = new List<NextStep>();
        int wait = os.Count(o => o.Status == OrderStatus.Placed);
        int ready = os.Count(o => o.Status == OrderStatus.Accepted && o.Logistics != null && o.Logistics.BookingStatus == BookingStatus.Assigned);
        int arranging = os.Count(o => o.Status == OrderStatus.Accepted && (o.Logistics == null || o.Logistics.BookingStatus == BookingStatus.PendingAssignment));
        int onway = os.Count(o => o.Status == OrderStatus.Accepted && Shipped(o));
        int offers = bid.CurrentValue.Enabled ? await db.Bids.CountAsync(b => b.BidStatus == BidStatus.Pending && b.Listing.FarmerId == uid) : 0;
        if (wait > 0) next.Add(new NextStep("📝", $"{wait} new order(s) need your answer. Accept or decline within 24 hours.", "/Orders", "warn"));
        if (ready > 0) next.Add(new NextStep("🚚", $"{ready} order(s) are ready. Give the goods to the driver and press “I handed over the goods”.", "/Orders", "warn"));
        if (arranging > 0) next.Add(new NextStep("⏳", $"Transport is being arranged for {arranging} order(s). No vehicle? You can deliver yourself.", "/Orders", "info"));
        if (onway > 0) next.Add(new NextStep("📦", $"{onway} order(s) are on the way. Waiting for the buyer to confirm.", "/Orders", "info"));
        if (offers > 0) next.Add(new NextStep("🔨", $"{offers} buyer offer(s) are waiting. Choose the one you like.", "/Bids/Manage", "warn"));
        if (d.Active == 0) next.Add(new NextStep("🧺", "Add your first produce so buyers can order.", "/Listings/Create", "warn"));
        if (!next.Any()) next.Add(new NextStep("✅", "You are all caught up. New orders will appear here and in your 🔔 notifications.", "/Listings", "ok"));
        ViewBag.Next = next;
        return View();
    }

    [Authorize(Roles = "Buyer")]
    public async Task<IActionResult> Buyer()
    {
        await orders.ExpireStaleAsync();
        var uid = um.GetUserId(User);
        var os = await orders.GetBuyerOrdersAsync(uid);
        var days = Days(14);
        bool live(Order o) => o.Status != OrderStatus.Rejected && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Expired;
        var spend = days.Select(x => os.Where(o => live(o) && o.CreatedAt.Date == x).Sum(o => o.TotalAmount)).ToList();
        var st = os.GroupBy(o => o.Status).Select(g => new { k = g.Key.ToString(), n = g.Count() }).ToList();
        ViewBag.Open = os.Count(o => o.Status == OrderStatus.Placed || o.Status == OrderStatus.Accepted);
        ViewBag.Done = os.Count(o => o.Status == OrderStatus.Completed); ViewBag.Total = os.Count;
        ViewBag.Spent = os.Where(o => o.Status == OrderStatus.Completed).Sum(o => o.TotalAmount);
        ViewBag.Dash = JsonSerializer.Serialize(new { labels = days.Select(x => x.ToString("dd MMM")), spend, status = new { labels = st.Select(x => x.k), data = st.Select(x => x.n) } });
        ViewBag.Recent = os.Take(5).ToList();
        ViewBag.Picks = (await produce.SearchListingsAsync(null, null, null, null, null, null)).Take(4).ToList();

        var next = new List<NextStep>();
        var onway = os.Where(o => o.Status == OrderStatus.Accepted && Shipped(o)).ToList();
        int wait = os.Count(o => o.Status == OrderStatus.Placed), arranging = os.Count(o => o.Status == OrderStatus.Accepted && !Shipped(o));
        int offers = bid.CurrentValue.Enabled ? await db.Bids.CountAsync(b => b.BidStatus == BidStatus.Pending && b.BuyerId == uid) : 0;
        foreach (var o in onway) next.Add(new NextStep("📦", $"Order {o.OrderNo} is on the way. When it arrives, press “I received the goods” and pay the farmer.", "/Orders", "warn"));
        if (wait > 0) next.Add(new NextStep("⏳", $"{wait} order(s) are waiting for the farmer to accept (they have 24 hours). Nothing is charged.", "/Orders", "info"));
        if (arranging > 0) next.Add(new NextStep("🚚", $"{arranging} confirmed order(s): transport is being arranged.", "/Orders", "info"));
        if (offers > 0) next.Add(new NextStep("🔨", $"{offers} offer(s) are waiting for the farmer's decision.", "/Bids/Mine", "info"));
        if (!next.Any()) next.Add(new NextStep("🛒", "Browse the marketplace and place your first order.", "/Market", "ok"));
        ViewBag.Next = next;
        return View();
    }
}