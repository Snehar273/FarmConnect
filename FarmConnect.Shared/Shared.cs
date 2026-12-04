using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace FarmConnect.Shared;

public static class AppRoles { public const string Farmer = "Farmer", Buyer = "Buyer", Admin = "Admin"; }

// Fixed demo user ids so the three separate databases can refer to the same people without foreign keys.
public static class DemoIds
{
    public const string Farmer = "11111111-1111-1111-1111-111111111111";
    public const string Buyer = "22222222-2222-2222-2222-222222222222";
    public const string Admin = "33333333-3333-3333-3333-333333333333";
}

public class JwtSettings
{
    public string Issuer { get; set; } = "FarmConnect";
    public string Audience { get; set; } = "FarmConnect.Clients";
    public string Key { get; set; }
    public int ExpiryMinutes { get; set; } = 120;
}

public static class ClaimsExtensions
{
    public static string UserId(this ClaimsPrincipal u) => u.FindFirst("sub")?.Value;
    public static string DisplayName(this ClaimsPrincipal u) => u.FindFirst("name")?.Value;
    public static string Location(this ClaimsPrincipal u) => u.FindFirst("location")?.Value;
}

public class Result<T>
{
    public T Value { get; init; }
    public int Status { get; init; } = 200;
    public string Error { get; init; }
    public bool Ok => Error == null;
    public static Result<T> Success(T value, int status = 200) => new() { Value = value, Status = status };
    public static Result<T> Fail(int status, string error) => new() { Status = status, Error = error };
}

public abstract class ApiBase : ControllerBase
{
    protected IActionResult Fail(int status, string message) =>
        StatusCode(status, new ProblemDetails { Status = status, Title = message });
    protected IActionResult Reply<T>(Result<T> r) => r.Ok ? StatusCode(r.Status, r.Value) : Fail(r.Status, r.Error);
}

// ---- contract between Produce API and Order API ----
public class InternalCreateOrderDto
{
    [Required, StringLength(50)] public string IdempotencyKey { get; set; }
    [Required] public string BuyerId { get; set; }
    [Required] public string FarmerId { get; set; }
    [Range(1, int.MaxValue)] public int ListingId { get; set; }
    [Required, StringLength(120)] public string ProduceName { get; set; }
    [Required, StringLength(20)] public string Unit { get; set; }
    [Range(0.01, 1000000)] public decimal Quantity { get; set; }
    [Range(0.01, 1000000)] public decimal UnitPrice { get; set; }
    [StringLength(80)] public string PickupLocation { get; set; }
    [StringLength(200)] public string DeliveryLocation { get; set; }
}

public class InternalOrderResult
{
    public int OrderId { get; set; }
    public string OrderNo { get; set; }
    public string Status { get; set; }
    public decimal TotalAmount { get; set; }
    public bool AlreadyExisted { get; set; }
}

// Service-to-service calls carry a shared secret header (never exposed to browsers/Postman users).
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalApiKeyAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
{
    public int Order => -3000;
    public async Task OnActionExecutionAsync(ActionExecutingContext ctx, ActionExecutionDelegate next)
    {
        var expected = ctx.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Internal:ApiKey"] ?? "";
        var given = ctx.HttpContext.Request.Headers["X-Internal-Key"].ToString();
        var ok = expected.Length > 0 &&
                 CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(expected));
        if (!ok)
        {
            ctx.Result = new UnauthorizedObjectResult(new ProblemDetails { Status = 401, Title = "Missing or invalid internal API key." });
            return;
        }
        await next();
    }
}

public class ErrorMiddleware(RequestDelegate next, ILogger<ErrorMiddleware> log)
{
    public async Task Invoke(HttpContext ctx)
    {
        try { await next(ctx); }
        catch (Exception ex)
        {
            log.LogError(ex, "Unhandled error on {Path}", ctx.Request.Path);
            if (ctx.Response.HasStarted) throw;
            ctx.Response.Clear();
            ctx.Response.StatusCode = 500;
            await ctx.Response.WriteAsJsonAsync(new ProblemDetails { Status = 500, Title = "Unexpected server error. Please try again." });
        }
    }
}

public static class SharedExtensions
{
    public static string RequireSetting(this IConfiguration c, string key)
    {
        var v = c[key];
        if (string.IsNullOrWhiteSpace(v))
            throw new InvalidOperationException($"Required setting '{key}' is missing. Run scripts\\set-secrets.ps1 once, and start the API with ASPNETCORE_ENVIRONMENT=Development.");
        return v;
    }

    public static IServiceCollection AddFarmConnectJwt(this IServiceCollection services, IConfiguration cfg)
    {
        var jwt = cfg.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
        if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
            throw new InvalidOperationException("Setting 'Jwt:Key' is missing or shorter than 32 characters. Run scripts\\set-secrets.ps1.");
        services.AddSingleton(jwt);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = jwt.Issuer,
                ValidateAudience = true, ValidAudience = jwt.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1),
                NameClaimType = "sub", RoleClaimType = "role"
            };
        });
        services.AddAuthorization();
        return services;
    }

    public static IServiceCollection AddFarmConnectSwagger(this IServiceCollection services, string title)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo { Title = title, Version = "v1" });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization", Type = SecuritySchemeType.Http, Scheme = "bearer",
                BearerFormat = "JWT", In = ParameterLocation.Header, Description = "Paste only the token (no 'Bearer ' prefix)."
            });
            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() }
            });
        });
        return services;
    }
}
