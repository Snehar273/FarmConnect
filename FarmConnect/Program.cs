using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;


var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => { o.AddServerHeader = false; o.Limits.MaxRequestBodySize = 6_000_000; });

// ---- required settings: only NAMES are ever reported, never values
var conn = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(conn))
    throw new InvalidOperationException("Required setting 'ConnectionStrings:Default' is missing. Local: dotnet user-secrets set \"ConnectionStrings:Default\" \"<value>\" (and run with ASPNETCORE_ENVIRONMENT=Development). Server: set the environment variable ConnectionStrings__Default.");
if (!builder.Environment.IsDevelopment() && conn.Contains("FarmConnect#2026", StringComparison.Ordinal))
    throw new InvalidOperationException("The demo database password must not be used outside Development. Provide your own through ConnectionStrings__Default.");

builder.Services.Configure<BiddingOptions>(builder.Configuration.GetSection("Features:Bidding"));
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(conn));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 8;
    o.Password.RequiredUniqueChars = 4;
    o.Lockout.AllowedForNewUsers = true;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/Denied";
    o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Lax; o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromHours(8); o.SlidingExpiration = true;
});
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.AddAntiforgery(o => { o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Strict; o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; });

// keys that protect cookies/tokens survive restarts
var keys = builder.Configuration["DataProtection:KeysPath"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FarmConnect", "keys");
builder.Services.AddDataProtection().SetApplicationName("FarmConnect").PersistKeysToFileSystem(new DirectoryInfo(keys));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));   // every POST is checked, even if a form forgot the token
builder.Services.AddStackExchangeRedisCache(o =>
{
    var rc = builder.Configuration["Redis:Configuration"];
    o.Configuration = string.IsNullOrWhiteSpace(rc) ? "localhost:6379,abortConnect=false,connectTimeout=1500,syncTimeout=1500" : rc;
    o.InstanceName = "farmconnect:";
});

builder.Services.AddScoped<IFarmerService, FarmerService>();
builder.Services.AddScoped<IProduceService, ProduceService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ILogisticsService, LogisticsService>();
builder.Services.AddScoped<IPriceCacheService, PriceCacheService>();
builder.Services.AddScoped<IBidService, BidService>();
builder.Services.AddScoped<IEventHandler, OrderPlacedHandler>();
builder.Services.AddHostedService<OutboxProcessor>();
builder.Services.Configure<HostOptions>(o => o.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(1));   //m3
builder.Services.AddScoped<IEventHandler, OrderAcceptedHandler>();
builder.AddFarmConnectAi();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await DbSeeder.InitAsync(scope.ServiceProvider, app.Configuration);
    await app.InitFarmConnectAiAsync();

if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Home/Error"); app.UseHsts(); }
app.UseHttpsRedirection();

const string csp = "default-src 'self'; script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
    "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com https://cdn.jsdelivr.net; " +
    "img-src 'self' data: https://images.unsplash.com; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none'";
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff"; h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin"; h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    h[app.Environment.IsDevelopment() ? "Content-Security-Policy-Report-Only" : "Content-Security-Policy"] = csp;
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (ctx, next) => { if (ctx.User.Identity?.IsAuthenticated == true) ctx.Response.Headers["Cache-Control"] = "no-store"; await next(); });
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();