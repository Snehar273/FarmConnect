using System.Net.Http.Json;

namespace FarmConnect.McpServer;

/// <summary>Calls the two FarmConnect REST endpoints. No price calculation happens in this project.</summary>
public class FarmConnectApi(HttpClient http, IHttpContextAccessor context)
{
    public const string KeyHeader = "x-api-key";

    string CallerKey => context.HttpContext?.Request.Headers[KeyHeader].ToString() ?? "";

    async Task<(int Status, string Body)> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        // The caller's key is passed on, so FarmConnect decides which farmer this is.
        req.Headers.TryAddWithoutValidation(KeyHeader, CallerKey);
        try
        {
            using var res = await http.SendAsync(req, ct);
            return ((int)res.StatusCode, await res.Content.ReadAsStringAsync(ct));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return (503, "{\"error\":\"The FarmConnect application is not reachable. Is it running?\"}");
        }
    }

    public async Task<bool> IsValidKeyAsync(CancellationToken ct) =>
        (await SendAsync(new HttpRequestMessage(HttpMethod.Get, "api/ai/whoami"), ct)).Status == 200;

    public async Task<string> AnalysisAsync(int? produceId, string produce, CancellationToken ct)
    {
        var query = produceId.HasValue ? $"produceId={produceId}" : $"produce={Uri.EscapeDataString(produce ?? "")}";
        return (await SendAsync(new HttpRequestMessage(HttpMethod.Get, "api/ai/market-analysis?" + query), ct)).Body;
    }

    public async Task<string> RecommendAsync(int produceId, decimal quantity, string farmerLocation, bool confirm, CancellationToken ct) =>
        (await SendAsync(new HttpRequestMessage(HttpMethod.Post, "api/ai/sell-recommendations")
        {
            Content = JsonContent.Create(new { produceId, quantity, farmerLocation, confirm })
        }, ct)).Body;
}
