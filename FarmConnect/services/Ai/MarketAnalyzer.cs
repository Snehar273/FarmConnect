using System.Globalization;
namespace FarmConnect.Services;

/// <summary>
/// Pure calculations over historical prices (no database, no AI model), so every number is testable.
/// This is statistics on past records. It is not machine learning and not a forecast.
/// </summary>
public static class MarketAnalyzer
{
    public const decimal TrendThresholdPercent = 3m;
    public const int StaleAfterDays = 7;
    const decimal CloseCallRatio = 0.99m;

    public static decimal? ToPerKg(decimal price, string unit) => (unit ?? "").Trim().ToLowerInvariant() switch
    {
        "kg" => price,
        "quintal" => price / 100m,
        "ton" => price / 1000m,
        _ => null
    };

    static decimal R(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    static string Money(decimal v) => "₹" + v.ToString("#,0.##", CultureInfo.InvariantCulture);

    public static MarketAnalysis Analyze(Produce produce, IEnumerable<PriceHistoryView> rows, DateTime today)
    {
        var clean = new List<(string Market, DateTime Date, decimal Modal, decimal Min, decimal Max, bool Sample)>();
        var skipped = 0;
        foreach (var r in rows ?? Enumerable.Empty<PriceHistoryView>())
        {
            var modal = ToPerKg(r.ModalPrice, r.Unit);
            var valid = modal is > 0 && !string.IsNullOrWhiteSpace(r.MarketName) && r.PriceDate.Date <= today.Date
                        && r.MinPrice > 0 && r.MinPrice <= r.ModalPrice && r.ModalPrice <= r.MaxPrice;
            if (!valid) { skipped++; continue; }
            clean.Add((r.MarketName.Trim(), r.PriceDate.Date, modal.Value, ToPerKg(r.MinPrice, r.Unit).Value,
                ToPerKg(r.MaxPrice, r.Unit).Value, (r.Source ?? "").Contains("sample", StringComparison.OrdinalIgnoreCase)));
        }

        if (clean.Count == 0)
            return new(produce.ProduceId, produce.Name, produce.Emoji, null, 0, false, skipped, "kg", new());

        // All windows end on the newest record, so every market is compared over the same dates.
        var asOf = clean.Max(x => x.Date);
        var from30 = asOf.AddDays(-29);
        var markets = new List<MarketStat>();

        foreach (var g in clean.Where(x => x.Date >= from30).GroupBy(x => x.Market, StringComparer.OrdinalIgnoreCase))
        {
            var days = g.GroupBy(x => x.Date).OrderBy(d => d.Key)
                        .Select(d => new PricePoint(d.Key, R(d.Average(x => x.Modal)))).ToList();
            var last7 = days.Where(d => d.Date > asOf.AddDays(-7)).ToList();
            var prev7 = days.Where(d => d.Date <= asOf.AddDays(-7) && d.Date > asOf.AddDays(-14)).ToList();
            decimal? avg7 = last7.Count > 0 ? R(last7.Average(d => d.Price)) : null;
            decimal? change = last7.Count > 0 && prev7.Count > 0
                ? Math.Round((last7.Average(d => d.Price) - prev7.Average(d => d.Price)) / prev7.Average(d => d.Price) * 100m, 1)
                : null;

            markets.Add(new MarketStat(g.Key, avg7, R(days.Average(d => d.Price)), R(g.Max(x => x.Max)), R(g.Min(x => x.Min)),
                days.Max(d => d.Price), days[^1].Price, change, TrendOf(change), days.Count, days));
        }

        return new(produce.ProduceId, produce.Name, produce.Emoji, asOf, Math.Max(0, (today.Date - asOf).Days),
            clean.Any(x => x.Sample), skipped, "kg",
            markets.OrderByDescending(m => m.Average7Days ?? 0).ThenBy(m => m.Market).ToList());
    }

    public static string TrendOf(decimal? changePercent) =>
        changePercent == null ? "Unknown" :
        changePercent > TrendThresholdPercent ? "Increasing" :
        changePercent < -TrendThresholdPercent ? "Decreasing" : "Stable";

    static bool Covers(string areas, string place) =>
        !string.IsNullOrWhiteSpace(place) && (areas ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(a => place.Contains(a, StringComparison.OrdinalIgnoreCase));

    /// <summary>Cheapest available partner for the route. Null means the cost is unknown (never treated as zero).</summary>
    public static TransportQuote Quote(IEnumerable<LogisticsPartner> partners, string from, string to, decimal kg)
    {
        var p = (partners ?? Enumerable.Empty<LogisticsPartner>())
            .Where(x => x.Status == "Active" && x.IsAvailable && x.CapacityKg >= kg
                        && Covers(x.PickupAreas, from) && Covers(x.DeliveryAreas, to))
            .OrderBy(x => x.RatePerKg).FirstOrDefault();
        return p == null ? null : new TransportQuote(p.PartnerName, R(kg * p.RatePerKg));
    }

    /// <summary>Returns null when there is not enough usable data to recommend anything.</summary>
    public static Recommendation Recommend(MarketAnalysis a, decimal kg, string location, IEnumerable<LogisticsPartner> partners)
    {
        var partnerList = (partners ?? Enumerable.Empty<LogisticsPartner>()).ToList();
        var options = a.Markets.Where(m => m.Average7Days.HasValue).Select(m =>
        {
            var gross = R(kg * m.Average7Days.Value);
            var q = Quote(partnerList, location, m.Market, kg);
            return new MarketOption(0, m.Market, m.Average7Days.Value, gross, q?.Cost, q?.Partner,
                q == null ? null : gross - q.Cost, m.Trend, m.ChangePercent, m.Average30Days, m.Highest, m.Lowest, m.BestModal, m.DaysOfData);
        })
        // Markets with a known net amount come first; unknown transport is never assumed to be free.
        .OrderByDescending(o => o.NetRevenue.HasValue)
        .ThenByDescending(o => o.NetRevenue ?? o.GrossRevenue)
        .ThenByDescending(o => o.ChangePercent ?? 0)
        .ToList();

        if (options.Count == 0) return null;

        // Close call (within 1%): prefer a rising market over a falling one.
        var closeCallSwap = options.Count > 1 && options[0].NetRevenue is > 0 && options[1].NetRevenue.HasValue
            && options[0].Trend == "Decreasing" && options[1].Trend == "Increasing"
            && options[1].NetRevenue.Value >= options[0].NetRevenue.Value * CloseCallRatio;
        if (closeCallSwap) (options[0], options[1]) = (options[1], options[0]);

        options = options.Select((o, i) => o with { Rank = i + 1 }).ToList();
        var best = options[0];

        var reasons = new List<Reason>();
        reasons.Add(new("💰", $"{Money(best.PricePerKg)}/kg average over the latest 7 days of records"));
        if (best.NetRevenue.HasValue)
            reasons.Add(new("🚚", closeCallSwap
                ? "Almost the same money as the next market, and the price here is rising"
                : $"Highest amount after estimated transport: {Money(best.NetRevenue.Value)}"));
        else
            reasons.Add(new("⚖️", "Ranked by price only, because no transport cost is available"));
        reasons.Add(best.Trend switch
        {
            "Increasing" => new Reason("📈", $"Price up {best.ChangePercent:0.#}% on the week before"),
            "Decreasing" => new Reason("📉", $"Price down {Math.Abs(best.ChangePercent ?? 0):0.#}% on the week before"),
            "Stable" => new Reason("➡️", "Price has been steady for two weeks"),
            _ => new Reason("❔", "Not enough older records to show a trend")
        });
        reasons.Add(new("🗓️", $"{best.DaysOfData} days of records in the last 30"));

        var warnings = new List<string>();
        if (a.DataAgeDays > 3) warnings.Add($"The newest price is {a.DataAgeDays} days old. Check today's price before you travel.");
        if (a.IsSampleData) warnings.Add("These are sample demo prices, not live market prices.");
        var unknownHigher = options.Skip(1).FirstOrDefault(o => o.NetRevenue == null && best.NetRevenue.HasValue && o.GrossRevenue > best.GrossRevenue);
        if (unknownHigher != null) warnings.Add($"{unknownHigher.Market} shows a higher price, but its transport cost is unknown.");
        if (best.TransportCost == null) warnings.Add("Transport cost is unknown, so the net amount cannot be estimated.");
        if (best.NetRevenue <= 0) warnings.Add("Estimated transport costs as much as the sale or more. Selling nearby may be better.");
        if (a.SkippedRecords > 0) warnings.Add($"{a.SkippedRecords} invalid price record(s) were ignored.");

        var (confidence, score) = Confidence(best.DaysOfData, a.DataAgeDays, a.IsSampleData);
        var (window, tip) = SellingWindow(best.Trend, a.DataAgeDays, a.Markets.First(m => m.Market == best.Market).Series);

        return new(a.ProduceId, a.Produce, a.Emoji, kg, location, best.Market, best.PricePerKg, best.BestModal, best.Trend,
            best.ChangePercent, window, tip, best.GrossRevenue, best.TransportCost, best.TransportPartner, best.NetRevenue,
            confidence, score, reasons, warnings, options, a.DataUpTo.Value, a.DataAgeDays, a.IsSampleData);
    }

    /// <summary>A data-quality indicator (amount and freshness of records), not a probability of profit.</summary>
    public static (string Label, int Score) Confidence(int daysOfData, int ageDays, bool sample)
    {
        var level = daysOfData >= 20 ? 3 : daysOfData >= 10 ? 2 : 1;
        if (ageDays > 3 || sample) level = Math.Min(level, 2);
        if (ageDays > StaleAfterDays) level = 1;
        return level switch { 3 => ("High", 90), 2 => ("Medium", 60), _ => ("Low", 30) };
    }

    public static (string Window, string Tip) SellingWindow(string trend, int ageDays, List<PricePoint> series)
    {
        if (ageDays > StaleAfterDays) return ("Check today's price first", "The records are too old to suggest a selling day.");
        var window = trend switch
        {
            "Increasing" => "Within the next 2-3 days",
            "Decreasing" => "Today or tomorrow",
            "Stable" => "Any day this week",
            _ => "Check today's price first"
        };
        var tip = trend == "Increasing" ? "Watch the price daily. Do not wait if your produce may spoil." : "Fresh produce sells better. Avoid long storage.";

        // Weekday pattern: only reported with 3+ weeks of data and a visible (3%+) difference.
        if (series != null && series.Count >= 21)
        {
            var byDay = series.GroupBy(p => p.Date.DayOfWeek).Where(g => g.Count() >= 3)
                .Select(g => new { g.Key, Avg = g.Average(p => p.Price) }).OrderByDescending(x => x.Avg).ToList();
            if (byDay.Count >= 5 && byDay[0].Avg >= byDay[^1].Avg * 1.03m)
                tip = $"In past records, {byDay[0].Key}s paid the most. This is a past pattern, not a promise.";
        }
        return (window, tip);
    }
}
