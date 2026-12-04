using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
namespace FarmConnect.Services;

/// <summary>All M4 registrations in one place, so Program.cs needs only two new lines.</summary>
public static class AiSetup
{
    public static WebApplicationBuilder AddFarmConnectAi(this WebApplicationBuilder builder)
    {
        var s = builder.Services;
        // same database as the rest of the app, however its connection string is configured (including Key Vault)
        s.AddDbContext<AiDbContext>((sp, o) => o.UseSqlServer(sp.GetRequiredService<ApplicationDbContext>().Database.GetConnectionString()));
        s.AddScoped<IMarketDataSource, MarketDataSource>();
        s.AddScoped<IMarketRecommendationService, MarketRecommendationService>();
        s.AddScoped<IRecommendationStore, RecommendationStore>();
        s.AddSingleton<KnowledgeBase>();
        s.AddHttpClient<IHelpAssistant, HelpAssistant>(c => c.Timeout = TimeSpan.FromSeconds(25));
        s.AddAuthentication().AddScheme<AuthenticationSchemeOptions, ApiKeyAuthHandler>(ApiKeyAuthHandler.SchemeName, null);
        s.Configure<RateLimiterOptions>(o => o.AddPolicy("ai", ctx => RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })));
        return builder;
    }

    public static async Task InitFarmConnectAiAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AiDbContext>().Database.ExecuteSqlRawAsync(AiDbContext.SchemaSql);
    }
}
