using FarmConnect.ProduceAPI.Data;
using FarmConnect.ProduceAPI.Services;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;
var conn = cfg.RequireSetting("ConnectionStrings:Default");
var internalKey = cfg.RequireSetting("Internal:ApiKey");
var orderUrl = (cfg["Services:OrderApi"] ?? "http://localhost:5103").TrimEnd('/') + "/";

builder.Services.AddDbContext<ProduceDbContext>(o => o.UseSqlServer(conn));
builder.Services.AddFarmConnectJwt(cfg);
builder.Services.AddHttpClient<IOrderApiClient, OrderApiClient>(c =>
{
    c.BaseAddress = new Uri(orderUrl);
    c.Timeout = TimeSpan.FromSeconds(10);
    c.DefaultRequestHeaders.Add("X-Internal-Key", internalKey);
});
builder.Services.AddScoped<IListingService, ListingService>();
builder.Services.AddScoped<IBidService, BidService>();
builder.Services.AddControllers();
builder.Services.AddFarmConnectSwagger("FarmConnect Produce API");

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProduceDbContext>();
    if (db.Database.GetMigrations().Any()) await db.Database.MigrateAsync();
    else await db.Database.EnsureCreatedAsync();
    await ProduceSeeder.RunAsync(db);
}

app.UseMiddleware<ErrorMiddleware>();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { service = "ProduceAPI", status = "healthy" }));
app.Run();
