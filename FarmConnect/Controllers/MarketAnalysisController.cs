using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.RateLimiting;

namespace FarmConnect.Controllers;

public class SellRequest
{
    [Required, Range(1, int.MaxValue)] public int? ProduceId { get; set; }
    [Required, Range(1, 100000)] public decimal? Quantity { get; set; }
    [Required, StringLength(80)] public string FarmerLocation { get; set; }
    /// <summary>Nothing is saved unless this is true (the farmer's approval).</summary>
    public bool Confirm { get; set; }
}

[ApiController, Route("api/ai"), IgnoreAntiforgeryToken, EnableRateLimiting("ai")]
[Authorize(AuthenticationSchemes = ApiKeyAuthHandler.SchemeName, Roles = "Farmer")]
public class MarketAnalysisController(IMarketRecommendationService advisor, IRecommendationStore store) : ControllerBase
{
    [HttpGet("whoami")]
    public IActionResult WhoAmI() => Ok(new { name = User.Identity.Name, role = "Farmer" });

    /// <summary>GET /api/ai/market-analysis?produceId=1  (or ?produce=Tomato)</summary>
    [HttpGet("market-analysis")]
    public async Task<IActionResult> Analysis([FromQuery] int? produceId, [FromQuery] string produce = null)
    {
        if (produceId == null && string.IsNullOrWhiteSpace(produce))
            return Problem("Send produceId or produce.", statusCode: 400);
        var a = await advisor.AnalyzeAsync(produceId, produce);
        if (a == null)
            return NotFound(new { error = "Produce not found.", available = (await advisor.GetProduceAsync()).Select(p => new { p.ProduceId, p.Name }) });

        return Ok(new
        {
            a.ProduceId, a.Produce, a.Unit, a.DataUpTo, a.DataAgeDays, a.IsSampleData,
            insufficientData = a.Markets.Count == 0,
            markets = a.Markets.Select(m => new
            {
                m.Market, averagePrice = m.Average7Days, average7Days = m.Average7Days, average30Days = m.Average30Days,
                highest = m.Highest, lowest = m.Lowest, changePercent = m.ChangePercent, m.Trend, m.DaysOfData
            })
        });
    }

    /// <summary>POST /api/ai/sell-recommendations  (confirm=false previews, confirm=true saves)</summary>
    [HttpPost("sell-recommendations")]
    public async Task<IActionResult> Sell([FromBody] SellRequest m)
    {
        var r = await advisor.RecommendAsync(m.ProduceId.Value, m.Quantity.Value, m.FarmerLocation);
        if (!r.Ok) return Problem(r.Error, statusCode: 400);
        if (!m.Confirm)
            return Ok(new { saved = false, message = "Preview only. Ask the farmer to approve, then send confirm=true.", recommendation = r.Value });

        var row = await store.SaveAsync(User.FindFirstValue(ClaimTypes.NameIdentifier), r.Value, "api");
        return StatusCode(201, new { saved = true, savedId = row.Id, message = "Recommendation saved.", recommendation = r.Value });
    }
}
