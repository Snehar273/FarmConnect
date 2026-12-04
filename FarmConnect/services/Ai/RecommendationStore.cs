namespace FarmConnect.Services;

public interface IRecommendationStore
{
    Task<SellRecommendation> SaveAsync(string farmerId, Recommendation r, string channel);
    Task<List<SellRecommendation>> ListAsync(string farmerId, int take = 12);
    Task<bool> DeleteAsync(string farmerId, int id);
}

/// <summary>Every query is filtered by the signed-in farmer's id.</summary>
public class RecommendationStore(AiDbContext db, ILogger<RecommendationStore> log) : IRecommendationStore
{
    public async Task<SellRecommendation> SaveAsync(string farmerId, Recommendation r, string channel)
    {
        var since = DateTime.Now.AddMinutes(-1);
        var same = await db.SellRecommendations.FirstOrDefaultAsync(x => x.FarmerId == farmerId && x.ProduceId == r.ProduceId
            && x.QuantityKg == r.QuantityKg && x.FarmerLocation == r.FarmerLocation && x.CreatedAt >= since);
        if (same != null) return same; // double click or retried tool call

        var text = string.Join(". ", r.Reasons.Select(x => x.Text).Concat(r.Warnings));
        var row = new SellRecommendation
        {
            FarmerId = farmerId, ProduceId = r.ProduceId, ProduceName = r.Produce, QuantityKg = r.QuantityKg,
            FarmerLocation = r.FarmerLocation, Market = r.Market, PricePerKg = r.PricePerKg, GrossRevenue = r.GrossRevenue,
            TransportCost = r.TransportCost, NetRevenue = r.NetRevenue, Trend = r.Trend, SellingWindow = r.SellingWindow,
            Confidence = r.Confidence, Explanation = text.Length > 1000 ? text[..1000] : text, DataUpTo = r.DataUpTo, Channel = channel
        };
        db.SellRecommendations.Add(row);
        await db.SaveChangesAsync();
        log.LogInformation("AI audit: recommendation {Id} saved for produce {ProduceId} via {Channel}", row.Id, row.ProduceId, channel);
        return row;
    }

    public Task<List<SellRecommendation>> ListAsync(string farmerId, int take = 12) =>
        db.SellRecommendations.AsNoTracking().Where(x => x.FarmerId == farmerId).OrderByDescending(x => x.CreatedAt).Take(take).ToListAsync();

    public async Task<bool> DeleteAsync(string farmerId, int id)
    {
        var n = await db.SellRecommendations.Where(x => x.Id == id && x.FarmerId == farmerId).ExecuteDeleteAsync();
        if (n > 0) log.LogInformation("AI audit: recommendation {Id} deleted by its owner", id);
        return n > 0;
    }
}
