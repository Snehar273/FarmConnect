using Microsoft.AspNetCore.RateLimiting;

namespace FarmConnect.Controllers;

public record AskRequest(string Question);

[Authorize]
public class AiController(IMarketRecommendationService advisor, IRecommendationStore store, IHelpAssistant help,
    IFarmerService farmers, UserManager<ApplicationUser> um) : Controller
{
    [Authorize(Roles = "Farmer")]
    public async Task<IActionResult> MarketAdvisor(int? produceId, decimal? quantity, string location)
    {
        var uid = um.GetUserId(User);
        var vm = new AdvisorVm
        {
            Produce = await advisor.GetProduceAsync(),
            Locations = await advisor.GetLocationsAsync(),
            ProduceId = produceId,
            Quantity = quantity ?? 100,
            Location = location ?? (await farmers.GetFarmerProfileAsync(uid))?.Location,
            Saved = await store.ListAsync(uid)
        };
        if (!string.IsNullOrWhiteSpace(vm.Location) && !vm.Locations.Contains(vm.Location, StringComparer.OrdinalIgnoreCase))
            vm.Locations.Insert(0, vm.Location);

        if (Request.Query.ContainsKey("quantity"))
        {
            if (produceId == null) vm.Error = "Choose your produce.";
            else if (!ModelState.IsValid) vm.Error = "Check the quantity.";
            else
            {
                var r = await advisor.RecommendAsync(produceId.Value, vm.Quantity, vm.Location);
                vm.Result = r.Value; vm.Error = r.Error;
                if (r.Ok) vm.Chart = ChartJson(await advisor.AnalyzeAsync(produceId), r.Value);
            }
        }
        return View(vm);
    }

    static string ChartJson(MarketAnalysis a, Recommendation r)
    {
        var dates = a.Markets.SelectMany(m => m.Series.Select(p => p.Date)).Distinct().OrderBy(d => d).ToList();
        var labels = dates.Select(d => d.ToString("dd MMM")).ToList();
        var sets = a.Markets.Select(m => new
        {
            label = m.Market,
            data = dates.Select(d => m.Series.FirstOrDefault(p => p.Date == d)?.Price).ToList()
        }).ToList();
        // System.Text.Json escapes < > & by default, so this is safe inside a <script> block.
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            Lines = new { type = "line", labels, sets, y = "₹ per kg" },
            Compare = new { type = "bar", h = true, labels = r.Options.Select(o => o.Market), data = r.Options.Select(o => o.PricePerKg) }
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer")]
    public async Task<IActionResult> Save(int produceId, decimal quantity, string location)
    {
        // Recalculated on the server: prices sent by a browser are never trusted.
        var r = await advisor.RecommendAsync(produceId, quantity, location);
        if (!r.Ok) { TempData["Error"] = r.Error; return RedirectToAction(nameof(MarketAdvisor)); }
        await store.SaveAsync(um.GetUserId(User), r.Value, "web");
        TempData["Ok"] = "Recommendation saved.";
        return RedirectToAction(nameof(MarketAdvisor), new { produceId, quantity, location });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer")]
    public async Task<IActionResult> Delete(int id)
    {
        var ok = await store.DeleteAsync(um.GetUserId(User), id);
        TempData[ok ? "Ok" : "Error"] = ok ? "Saved advice removed." : "Not found.";
        return RedirectToAction(nameof(MarketAdvisor));
    }

    public IActionResult Help() => View();

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ai")]
    public async Task<IActionResult> Ask([FromBody] AskRequest m, CancellationToken ct)
    {
        var q = m?.Question?.Trim();
        if (string.IsNullOrEmpty(q) || q.Length > 300) return BadRequest(new { error = "Type a question of up to 300 characters." });
        return Json(await help.AskAsync(q, ct));
    }
}
