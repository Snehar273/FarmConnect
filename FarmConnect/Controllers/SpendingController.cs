using System.Globalization;
using System.Text.Json;
namespace FarmConnect.Controllers;

public record SpendRow(string Name, decimal Amount);

public class SpendVm
{
    public string Period { get; set; }
    public string Label { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public decimal Spent { get; set; }
    public decimal Pending { get; set; }
    public int PendingCount { get; set; }
    public decimal Average { get; set; }
    public List<Order> Orders { get; set; } = new();
    public List<SpendRow> ByProduce { get; set; } = new();
    public List<SpendRow> ByFarmer { get; set; } = new();
    public string BestDay { get; set; }
    public decimal BestDayAmount { get; set; }
    public string Chart { get; set; }
}

/// <summary>The buyer's version of the farmer's Earnings page. Only the signed-in buyer's own orders are used.</summary>
[Authorize(Roles = "Buyer")]
public class SpendingController(IOrderService orders, UserManager<ApplicationUser> um) : Controller
{
    static DateTime When(Order o) => (o.CompletedAt ?? o.CreatedAt).Date;
    static string Base(string produceName) => (produceName ?? "Other").Split(" · ")[0];

    public async Task<IActionResult> Index(string period = "month")
    {
        var mine = await orders.GetBuyerOrdersAsync(um.GetUserId(User));
        var today = DateTime.Today;
        var done = mine.Where(o => o.Status == OrderStatus.Completed).ToList();

        period = period is "week" or "month" or "year" or "all" ? period : "month";
        var (from, label) = period switch
        {
            "week" => (today.AddDays(-6), "Last 7 days"),
            "year" => (new DateTime(today.Year, today.Month, 1).AddMonths(-11), "Last 12 months"),
            "all" => (done.Count > 0 ? done.Min(When) : today.AddDays(-29), "All time"),
            _ => (today.AddDays(-29), "Last 30 days")
        };
        var inPeriod = done.Where(o => When(o) >= from && When(o) <= today).OrderByDescending(When).ToList();

        // Daily bars for short periods, monthly bars for long ones.
        var monthly = (today - from).TotalDays > 62;
        var keys = monthly
            ? Enumerable.Range(0, ((today.Year - from.Year) * 12 + today.Month - from.Month) + 1).Select(i => new DateTime(from.Year, from.Month, 1).AddMonths(i)).ToList()
            : Enumerable.Range(0, (int)(today - from).TotalDays + 1).Select(i => from.AddDays(i)).ToList();
        DateTime Key(Order o) => monthly ? new DateTime(When(o).Year, When(o).Month, 1) : When(o);
        var amounts = keys.Select(k => inPeriod.Where(o => Key(o) == k).Sum(o => o.TotalAmount)).ToList();
        decimal run = 0; var cum = amounts.Select(v => run += v).ToList();
        var fmt = monthly ? "MMM yy" : "dd MMM";

        var byProduce = inPeriod.SelectMany(o => o.Items).GroupBy(i => Base(i.ProduceName))
            .Select(g => new SpendRow(g.Key, g.Sum(i => i.Quantity * i.AgreedUnitPrice))).OrderByDescending(x => x.Amount).Take(6).ToList();
        var byFarmer = inPeriod.GroupBy(o => o.Farmer?.FullName ?? "Farmer")
            .Select(g => new SpendRow(g.Key, g.Sum(o => o.TotalAmount))).OrderByDescending(x => x.Amount).Take(6).ToList();
        var open = mine.Where(o => o.Status is OrderStatus.Placed or OrderStatus.Accepted).ToList();
        var best = amounts.Count > 0 && amounts.Max() > 0 ? amounts.IndexOf(amounts.Max()) : -1;

        return View(new SpendVm
        {
            Period = period, Label = label, From = from, To = today, Orders = inPeriod,
            Spent = inPeriod.Sum(o => o.TotalAmount), Pending = open.Sum(o => o.TotalAmount), PendingCount = open.Count,
            Average = inPeriod.Count == 0 ? 0 : inPeriod.Sum(o => o.TotalAmount) / inPeriod.Count,
            ByProduce = byProduce, ByFarmer = byFarmer,
            BestDay = best >= 0 ? keys[best].ToString(fmt, CultureInfo.InvariantCulture) : null, BestDayAmount = best >= 0 ? amounts[best] : 0,
            // System.Text.Json escapes < > & so this is safe inside a script block
            Chart = JsonSerializer.Serialize(new { charts = new object[] {
                new { id = "cSpend", type = "combo", labels = keys.Select(k => k.ToString(fmt, CultureInfo.InvariantCulture)),
                      bar = new { label = monthly ? "Spent per month (₹)" : "Spent per day (₹)", data = amounts }, line = new { label = "Running total (₹)", data = cum } },
                new { id = "cProd", type = "donut", labels = byProduce.Select(x => x.Name), data = byProduce.Select(x => x.Amount) },
                new { id = "cFarm", type = "bar", h = true, labels = byFarmer.Select(x => x.Name), data = byFarmer.Select(x => x.Amount) } } })
        });
    }
}
