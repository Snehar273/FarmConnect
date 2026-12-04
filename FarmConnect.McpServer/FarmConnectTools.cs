using System.ComponentModel;
using ModelContextProtocol.Server;

namespace FarmConnect.McpServer;

[McpServerToolType]
public class FarmConnectTools(FarmConnectApi api)
{
    [McpServerTool(Name = "get_market_price_analysis", ReadOnly = true)]
    [Description("Retrieves and compares historical market prices (rupees per kg) for one produce: 7-day and 30-day averages, " +
                 "highest, lowest, percentage change and trend for each market. Read only. Give produce (name) or produceId.")]
    public Task<string> GetMarketPriceAnalysis(
        [Description("Produce name, for example Tomato")] string produce = null,
        [Description("Produce id, if already known")] int? produceId = null,
        CancellationToken ct = default) => api.AnalysisAsync(produceId, produce, ct);

    [McpServerTool(Name = "generate_sell_recommendation", ReadOnly = false, Destructive = false)]
    [Description("Generates a selling recommendation for the signed-in farmer. With confirm=false it only previews. " +
                 "With confirm=true it SAVES it. Use confirm=true only after the farmer clearly said yes to saving.")]
    public Task<string> GenerateSellRecommendation(
        [Description("Produce id returned by get_market_price_analysis")] int produceId,
        [Description("Quantity in kilograms")] decimal quantity,
        [Description("Farmer's town, for example Coimbatore")] string farmerLocation,
        [Description("true only after the farmer approved saving")] bool confirm = false,
        CancellationToken ct = default) => api.RecommendAsync(produceId, quantity, farmerLocation, confirm, ct);
}
