using FarmConnect.OrderAPI.Background;
using FarmConnect.OrderAPI.Data;
using FarmConnect.OrderAPI.Services;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;
var conn = cfg.RequireSetting("ConnectionStrings:Default");
cfg.RequireSetting("Internal:ApiKey");

builder.Services.AddDbContext<OrderDbContext>(o => o.UseSqlServer(conn));
builder.Services.AddFarmConnectJwt(cfg);
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ILogisticsService, LogisticsService>();
builder.Services.AddScoped<IEventHandler, OrderAcceptedHandler>();
builder.Services.AddHostedService<OutboxProcessor>();
builder.Services.Configure<HostOptions>(o => o.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
builder.Services.AddControllers();
builder.Services.AddFarmConnectSwagger("FarmConnect Order API");

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    if (db.Database.GetMigrations().Any()) await db.Database.MigrateAsync();
    else await db.Database.EnsureCreatedAsync();
    await OrderSeeder.RunAsync(db);
}

app.UseMiddleware<ErrorMiddleware>();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { service = "OrderAPI", status = "healthy" }));
app.Run();
