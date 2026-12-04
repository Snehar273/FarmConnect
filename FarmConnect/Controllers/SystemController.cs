using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
namespace FarmConnect.Controllers;

[Authorize(Roles = "Admin")]
public class SystemController(ApplicationDbContext db, UserManager<ApplicationUser> um, IDistributedCache cache, IOptionsMonitor<BiddingOptions> bid, IConfiguration cfg, IHostEnvironment env) : Controller
{
    async Task<object> HealthAsync()
    {
        var sw = Stopwatch.StartNew(); bool dbOk; try { dbOk = await db.Database.CanConnectAsync(); } catch { dbOk = false; } var dbMs = sw.ElapsedMilliseconds;
        sw.Restart(); bool rOk;
        try { await cache.SetStringAsync("health:ping", "1", new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30) }); rOk = await cache.GetStringAsync("health:ping") != null; } catch { rOk = false; }
        var rMs = sw.ElapsedMilliseconds;
        long hits = PriceCacheService.Hits, sql = PriceCacheService.SqlReads;
        int users = 0, farmers = 0, buyers = 0, listings = 0, orders = 0, openBids = 0, accBids = 0, outOpen = 0, outFail = 0, pendLogi = 0, locked = 0;
        if (dbOk)
        {
            users = await db.Users.CountAsync(); farmers = await db.FarmerProfiles.CountAsync(); buyers = await db.BuyerProfiles.CountAsync();
            listings = await db.Listings.CountAsync(l => l.Status == ListingStatus.Active); orders = await db.Orders.CountAsync();
            openBids = await db.Bids.CountAsync(b => b.BidStatus == BidStatus.Pending); accBids = await db.Bids.CountAsync(b => b.BidStatus == BidStatus.Accepted);
            outOpen = await db.OutboxEvents.CountAsync(e => e.Status == OutboxStatus.Pending || e.Status == OutboxStatus.Processing);
            outFail = await db.OutboxEvents.CountAsync(e => e.Status == OutboxStatus.Failed);
            pendLogi = await db.LogisticsBookings.CountAsync(b => b.BookingStatus == BookingStatus.PendingAssignment);
            locked = await db.Users.CountAsync(u => u.LockoutEnd > DateTimeOffset.UtcNow);
        }
        return new
        {
            dbOk, dbMs, redisOk = rOk, redisMs = rMs, users, farmers, buyers, listings, orders, openBids, accBids, outOpen, outFail, pendLogi, locked, hits, sql,
            ratio = hits + sql == 0 ? 0 : (int)(hits * 100 / (hits + sql)), uptime = (int)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMinutes
        };
    }

    [HttpGet] public async Task<IActionResult> HealthJson() => Json(await HealthAsync());

    public async Task<IActionResult> Index()
    {
        var logs = await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.At).Take(60).ToListAsync();
        var ids = logs.Where(a => a.ActorId != null).Select(a => a.ActorId).Distinct().ToList();
        ViewBag.Names = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
        ViewBag.Config = ConfigInspector.Check(cfg, env.IsDevelopment());
        ViewBag.Bidding = bid.CurrentValue.Enabled; ViewBag.Env = env.EnvironmentName; ViewBag.Https = Request.IsHttps;
        ViewBag.Net = Environment.Version.ToString(); ViewBag.Os = RuntimeInformation.OSDescription;
        ViewBag.DemoAccounts = await db.Users.AnyAsync(u => u.Email == "farmer@demo.com" || u.Email == "buyer@demo.com");
        ViewBag.Admins = (await um.GetUsersInRoleAsync("Admin")).Count;
        ViewBag.ResetReq = await db.AuditLogs.CountAsync(a => a.Action == "PasswordResetRequested" && a.At > DateTime.UtcNow.AddDays(-3));
        var from = DateTime.UtcNow.Date.AddDays(-13);
        var recent = await db.AuditLogs.AsNoTracking().Where(a => a.At >= from).Select(a => a.At).ToListAsync();
        var days = Enumerable.Range(0, 14).Select(i => from.AddDays(i)).ToList();
        var byAct = await db.AuditLogs.GroupBy(a => a.Action).Select(g => new { k = g.Key, n = g.Count() }).OrderByDescending(x => x.n).Take(8).ToListAsync();
        ViewBag.Chart = JsonSerializer.Serialize(new { labels = days.Select(d => d.ToString("dd MMM")), perDay = days.Select(d => recent.Count(r => r.Date == d)), actions = new { labels = byAct.Select(x => x.k), data = byAct.Select(x => x.n) } });
        ViewBag.Snap = JsonSerializer.Serialize(await HealthAsync());
        return View(logs);
    }
}