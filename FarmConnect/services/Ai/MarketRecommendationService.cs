namespace FarmConnect.Services;

public interface IMarketDataSource
{
    Task<List<Produce>> GetAllProduceAsync();
    Task<List<PriceHistoryView>> GetPricesAsync(int produceId);
    Task<List<LogisticsPartner>> GetPartnersAsync();
}

/// <summary>Reuses the M1 SQL view (through the M2 Redis cache) and the M2 logistics partners.</summary>
public class MarketDataSource(IProduceService produce, IPriceCacheService prices, ILogisticsService logistics) : IMarketDataSource
{
    public Task<List<Produce>> GetAllProduceAsync() => produce.GetAllProduceAsync();
    public async Task<List<PriceHistoryView>> GetPricesAsync(int produceId) =>
        (await prices.GetPricesAsync(produceId, null, DateTime.Today.AddDays(-180), null)).Rows;
    public Task<List<LogisticsPartner>> GetPartnersAsync() => logistics.GetPartnersAsync();
}

public record RecommendationResult(bool Ok, string Error, Recommendation Value);

public interface IMarketRecommendationService
{
    Task<List<Produce>> GetProduceAsync();
    Task<List<string>> GetLocationsAsync();
    Task<MarketAnalysis> AnalyzeAsync(int? produceId, string produceName = null);
    Task<RecommendationResult> RecommendAsync(int produceId, decimal quantityKg, string location);
}

public class MarketRecommendationService(IMarketDataSource data) : IMarketRecommendationService
{
    public const decimal MaxQuantityKg = 100_000m;

    public Task<List<Produce>> GetProduceAsync() => data.GetAllProduceAsync();

    public async Task<List<string>> GetLocationsAsync() =>
        (await data.GetPartnersAsync())
            .SelectMany(p => (p.PickupAreas ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();

    public async Task<MarketAnalysis> AnalyzeAsync(int? produceId, string produceName = null)
    {
        var all = await data.GetAllProduceAsync();
        var name = produceName?.Trim();
        // Accept simple plurals too: "tomatoes" and "onions".
        var produce = produceId.HasValue
            ? all.FirstOrDefault(p => p.ProduceId == produceId)
            : string.IsNullOrEmpty(name) ? null : all.FirstOrDefault(p =>
                new[] { p.Name, p.Name + "s", p.Name + "es" }.Contains(name, StringComparer.OrdinalIgnoreCase));
        return produce == null ? null : MarketAnalyzer.Analyze(produce, await data.GetPricesAsync(produce.ProduceId), DateTime.Today);
    }

    public async Task<RecommendationResult> RecommendAsync(int produceId, decimal quantityKg, string location)
    {
        RecommendationResult Fail(string m) => new(false, m, null);
        location = location?.Trim();
        if (quantityKg <= 0 || quantityKg > MaxQuantityKg) return Fail($"Enter a quantity between 1 and {MaxQuantityKg:0} kg.");
        if (string.IsNullOrEmpty(location) || location.Length > 80) return Fail("Choose your location.");
        var analysis = await AnalyzeAsync(produceId);
        if (analysis == null) return Fail("That produce was not found.");
        var rec = MarketAnalyzer.Recommend(analysis, quantityKg, location, await data.GetPartnersAsync());
        return rec == null ? Fail($"Not enough recent price records for {analysis.Produce}.") : new(true, null, rec);
    }
}
