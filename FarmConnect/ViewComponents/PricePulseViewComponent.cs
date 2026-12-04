
// using System.Text.Json;

// namespace FarmConnect.ViewComponents;

// public record PulseItem(
//     int Id,
//     string Name,
//     string Emoji,
//     decimal Price,
//     decimal? DeltaPercent,
//     DateTime Date
// );

// public record PulseMarket(string Market, decimal Price);

// public class PulseVm
// {
//     public List<PulseItem> Board { get; set; } = new();
//     public PulseItem? Selected { get; set; }
//     public List<PulseMarket> Markets { get; set; } = new();
//     public string Trend { get; set; } = string.Empty;
//     public decimal? WeekChange { get; set; }
//     public int AgeDays { get; set; }
//     public bool Sample { get; set; }
//     public string Served { get; set; } = string.Empty;
//     public string ChartJson { get; set; } = string.Empty;
//     public string BaseQuery { get; set; } = string.Empty;
// }

// /// <summary>
// /// Market Pulse for the marketplace.
// /// Prices are converted to rupees per kg.
// /// </summary>
// public class PricePulseViewComponent(
//     IProduceService produce,
//     IPriceCacheService prices
// ) : ViewComponent
// {
//     public async Task<IViewComponentResult> InvokeAsync(int? fallbackId = null)
//     {
//         int.TryParse(Request.Query["pulse"], out var want);

//         var list = await produce.GetAllProduceAsync();
//         var from = DateTime.Today.AddDays(-30);

//         var vm = new PulseVm();

//         var rowsBy = new Dictionary<int,
//             List<(string Market, DateTime Date, decimal Kg, bool Sample)>>();

//         var served = new Dictionary<int, string>();

//         foreach (var p in list)
//         {
//             var res = await prices.GetPricesAsync(
//                 p.ProduceId, null, from, null
//             );

//             var rows = res.Rows
//                 .Select(r => new
//                 {
//                     Row = r,
//                     Kg = MarketAnalyzer.ToPerKg(r.ModalPrice, r.Unit)
//                 })
//                 .Where(x => x.Kg.HasValue && x.Kg.Value > 0)
//                 .Select(x => (
//                     Market: x.Row.MarketName,
//                     Date: x.Row.PriceDate.Date,
//                     Kg: x.Kg!.Value,
//                     Sample: (x.Row.Source ?? "").Contains(
//                         "sample",
//                         StringComparison.OrdinalIgnoreCase
//                     )
//                 ))
//                 .ToList();

//             if (rows.Count == 0)
//                 continue;

//             rowsBy[p.ProduceId] = rows;
//             served[p.ProduceId] = res.Source;

//             var days = rows
//                 .GroupBy(r => r.Date)
//                 .OrderBy(g => g.Key)
//                 .Select(g => (
//                     Date: g.Key,
//                     Avg: g.Average(r => r.Kg)
//                 ))
//                 .ToList();

//             var last = days[^1];

//             decimal? delta =
//                 days.Count > 1 && days[^2].Avg > 0
//                     ? Math.Round(
//                         (last.Avg - days[^2].Avg) / days[^2].Avg * 100,
//                         1
//                     )
//                     : null;

//             vm.Board.Add(new PulseItem(
//                 p.ProduceId,
//                 p.Name,
//                 p.Emoji,
//                 Math.Round(last.Avg, 2),
//                 delta,
//                 last.Date
//             ));
//         }

//         if (vm.Board.Count == 0)
//             return View(vm);

//         vm.Selected =
//             vm.Board.FirstOrDefault(b => b.Id == want)
//             ?? vm.Board.FirstOrDefault(b => b.Id == fallbackId)
//             ?? vm.Board[0];

//         var sel = rowsBy[vm.Selected.Id];

//         vm.Served = served[vm.Selected.Id];
//         vm.Sample = sel.Any(r => r.Sample);

//         vm.AgeDays = Math.Max(
//             0,
//             (DateTime.Today - vm.Selected.Date).Days
//         );

//         // Best market on the newest day each market reported.
//         vm.Markets = sel
//             .GroupBy(r => r.Market)
//             .Select(g =>
//             {
//                 var d = g.Max(r => r.Date);

//                 return new PulseMarket(
//                     g.Key,
//                     Math.Round(
//                         g.Where(r => r.Date == d).Average(r => r.Kg),
//                         2
//                     )
//                 );
//             })
//             .OrderByDescending(m => m.Price)
//             .ToList();

//         // Seven-day change: newest seven dates versus the seven before.
//         var dates = sel
//             .Select(r => r.Date)
//             .Distinct()
//             .OrderBy(d => d)
//             .ToList();

//         if (dates.Count >= 8)
//         {
//             decimal Avg(IEnumerable<DateTime> ds)
//             {
//                 var selectedDates = ds.ToHashSet();

//                 return sel
//                     .Where(r => selectedDates.Contains(r.Date))
//                     .Average(r => r.Kg);
//             }

//             var recent = Avg(dates.TakeLast(7));
//             var older = Avg(dates.SkipLast(7).TakeLast(7));

//             if (older > 0)
//             {
//                 vm.WeekChange = Math.Round(
//                     (recent - older) / older * 100,
//                     1
//                 );
//             }
//         }

//         vm.Trend = MarketAnalyzer.TrendOf(vm.WeekChange);

//         // Lines per market, last 14 dates.
//         // Missing dates are filled using the previous available price.
//         var show = dates.TakeLast(14).ToList();

//         var sets = sel
//             .GroupBy(r => r.Market)
//             .Select(g =>
//             {
//                 decimal? prev = null;

//                 var data = show.Select(d =>
//                 {
//                     var values = g
//                         .Where(r => r.Date == d)
//                         .Select(r => (decimal?)r.Kg)
//                         .ToList();

//                     if (values.Count > 0)
//                         prev = Math.Round(values.Average()!.Value, 2);

//                     return prev;
//                 }).ToList();

//                 return new
//                 {
//                     label = g.Key,
//                     data
//                 };
//             })
//             .ToList();

//         vm.ChartJson = JsonSerializer.Serialize(new
//         {
//             labels = show.Select(d => d.ToString("dd MMM")),
//             sets
//         });

//         vm.BaseQuery = string.Join(
//             "&",
//             Request.Query
//                 .Where(q =>
//                     q.Key != "pulse" &&
//                     !string.IsNullOrEmpty(q.Value)
//                 )
//                 .Select(q =>
//                     Uri.EscapeDataString(q.Key) + "=" +
//                     Uri.EscapeDataString(q.Value.ToString())
//                 )
//         );

//         return View(vm);
//     }
// }




using System.Text.Json;

namespace FarmConnect.ViewComponents;

public record PulseItem(
    int Id,
    string Name,
    string Emoji,
    decimal Price,
    decimal? DeltaPercent,
    DateTime Date
);

public record PulseMarket(string Market, decimal Price);

public class PulseVm
{
    public List<PulseItem> Board { get; set; } = new();
    public PulseItem? Selected { get; set; }
    public List<PulseMarket> Markets { get; set; } = new();
    public string Trend { get; set; } = "Unknown";
    public decimal? WeekChange { get; set; }
    public int AgeDays { get; set; }
    public bool Sample { get; set; }
    public bool HasWeekData { get; set; }
    public string Served { get; set; } = "No price data";
    public string ChartJson { get; set; } = "{}";
    public string BaseQuery { get; set; } = "";
}

public class PricePulseViewComponent(
    IProduceService produce,
    IPriceCacheService prices
) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int? fallbackId = null)
    {
        var query = Request.Query["q"].ToString().Trim();
        int.TryParse(Request.Query["pulse"], out var requestedId);

        var allProduce = await produce.GetAllProduceAsync();
        var vm = new PulseVm();

        var today = DateTime.Today;
        var weekStart = today.AddDays(-6);
        var boardFrom = today.AddDays(-30);

        var rowsById =
            new Dictionary<int, List<(string Market, DateTime Date, decimal Kg, bool Sample)>>();

        var servedById = new Dictionary<int, string>();

        // Fetch the last 30 days for the market board.
        foreach (var p in allProduce)
        {
            var result = await prices.GetPricesAsync(
                p.ProduceId, null, boardFrom, today
            );

            var rows = result.Rows
                .Select(r => new
                {
                    Row = r,
                    Kg = MarketAnalyzer.ToPerKg(r.ModalPrice, r.Unit)
                })
                .Where(x =>
                    x.Kg.HasValue &&
                    x.Kg.Value > 0 &&
                    !string.IsNullOrWhiteSpace(x.Row.MarketName) &&
                    x.Row.PriceDate.Date <= today
                )
                .Select(x => (
                    Market: x.Row.MarketName.Trim(),
                    Date: x.Row.PriceDate.Date,
                    Kg: x.Kg!.Value,
                    Sample: (x.Row.Source ?? "").Contains(
                        "sample",
                        StringComparison.OrdinalIgnoreCase
                    )
                ))
                .ToList();

            if (rows.Count == 0)
                continue;

            rowsById[p.ProduceId] = rows;
            servedById[p.ProduceId] = result.Source;

            var daily = rows
                .GroupBy(r => r.Date)
                .OrderBy(g => g.Key)
                .Select(g => new
                {
                    Date = g.Key,
                    Average = g.Average(r => r.Kg)
                })
                .ToList();

            var latest = daily[^1];

            decimal? delta = null;

            if (daily.Count >= 2 && daily[^2].Average > 0)
            {
                delta = Math.Round(
                    (latest.Average - daily[^2].Average)
                    / daily[^2].Average * 100m,
                    1
                );
            }

            vm.Board.Add(new PulseItem(
                p.ProduceId,
                p.Name,
                p.Emoji,
                Math.Round(latest.Average, 2),
                delta,
                latest.Date
            ));
        }

        // Resolve selection against ALL produce, not only the board.
        var selectedProduce =
            (requestedId > 0
                ? allProduce.FirstOrDefault(p => p.ProduceId == requestedId)
                : null)
            ?? (!string.IsNullOrWhiteSpace(query)
                ? allProduce.FirstOrDefault(p =>
                    p.Name.Equals(query, StringComparison.OrdinalIgnoreCase))
                  ?? allProduce.FirstOrDefault(p =>
                    p.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? (fallbackId.HasValue
                ? allProduce.FirstOrDefault(p => p.ProduceId == fallbackId.Value)
                : null)
            ?? (vm.Board.Count > 0
                ? allProduce.FirstOrDefault(p => p.ProduceId == vm.Board[0].Id)
                : null);

        if (selectedProduce == null)
        {
            vm.ChartJson = JsonSerializer.Serialize(new
            {
                labels = Enumerable.Range(0, 7)
                    .Select(i => weekStart.AddDays(i).ToString("dd MMM")),
                sets = Array.Empty<object>()
            });

            return View(vm);
        }

        // Keep the selected produce visible even when it has no records.
        var selectedBoardItem = vm.Board.FirstOrDefault(
            b => b.Id == selectedProduce.ProduceId
        );

        vm.Selected = selectedBoardItem ?? new PulseItem(
            selectedProduce.ProduceId,
            selectedProduce.Name,
            selectedProduce.Emoji,
            0m,
            null,
            DateTime.MinValue
        );

        var selectedRows = rowsById.TryGetValue(
            selectedProduce.ProduceId, out var foundRows)
            ? foundRows
            : new List<(string Market, DateTime Date, decimal Kg, bool Sample)>();

        vm.Served = servedById.TryGetValue(
            selectedProduce.ProduceId, out var source)
            ? source
            : "No price history for this produce";

        // Exactly seven calendar days, including today.
        var weekRows = selectedRows
            .Where(r => r.Date >= weekStart && r.Date <= today)
            .ToList();

        vm.HasWeekData = weekRows.Count > 0;
        vm.Sample = weekRows.Any(r => r.Sample);

        if (selectedRows.Count > 0)
        {
            var latestDate = selectedRows.Max(r => r.Date);
            vm.AgeDays = Math.Max(0, (today - latestDate).Days);
        }

        // Latest recorded price per market inside the selected week.
        vm.Markets = weekRows
            .GroupBy(r => r.Market)
            .Select(g =>
            {
                var latestMarketDate = g.Max(r => r.Date);

                return new PulseMarket(
                    g.Key,
                    Math.Round(
                        g.Where(r => r.Date == latestMarketDate)
                         .Average(r => r.Kg),
                        2
                    )
                );
            })
            .OrderByDescending(m => m.Price)
            .ToList();

        // Overall daily average across recorded market rows.
        // This is descriptive, not a market-specific trend.
        var dailyWeek = weekRows
            .GroupBy(r => r.Date)
            .OrderBy(g => g.Key)
            .Select(g => g.Average(r => r.Kg))
            .ToList();

        if (dailyWeek.Count >= 2 && dailyWeek[0] > 0)
        {
            vm.WeekChange = Math.Round(
                (dailyWeek[^1] - dailyWeek[0])
                / dailyWeek[0] * 100m,
                1
            );
        }

        vm.Trend = MarketAnalyzer.TrendOf(vm.WeekChange);

        // Seven fixed labels; missing observations remain null.
        var dates = Enumerable.Range(0, 7)
            .Select(i => weekStart.AddDays(i))
            .ToList();

        var sets = weekRows
            .GroupBy(r => r.Market)
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                label = g.Key,
                data = dates.Select(date =>
                {
                    var values = g
                        .Where(r => r.Date == date)
                        .Select(r => r.Kg)
                        .ToList();

                    return values.Count == 0
                        ? (decimal?)null
                        : Math.Round(values.Average(), 2);
                }).ToList()
            })
            .ToList();

        vm.ChartJson = JsonSerializer.Serialize(new
        {
            labels = dates.Select(d => d.ToString("dd MMM")),
            sets
        });

        vm.BaseQuery = string.Join(
            "&",
            Request.Query
                .Where(q =>
                    q.Key != "pulse" &&
                    !string.IsNullOrEmpty(q.Value)
                )
                .Select(q =>
                    Uri.EscapeDataString(q.Key) + "=" +
                    Uri.EscapeDataString(q.Value.ToString())
                )
        );

        return View(vm);
    }
}
