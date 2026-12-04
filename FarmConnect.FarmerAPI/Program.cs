using FarmConnect.FarmerAPI.Data;
using FarmConnect.FarmerAPI.Models;
using FarmConnect.FarmerAPI.Services;

var builder = WebApplication.CreateBuilder(args);
var conn = builder.Configuration.RequireSetting("ConnectionStrings:Default");

builder.Services.AddDbContext<FarmerDbContext>(o => o.UseSqlServer(conn));
builder.Services.AddIdentityCore<ApplicationUser>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 8;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddRoles<IdentityRole>().AddEntityFrameworkStores<FarmerDbContext>();

builder.Services.AddFarmConnectJwt(builder.Configuration);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<IFarmerService, FarmerService>();
builder.Services.AddControllers();
builder.Services.AddFarmConnectSwagger("FarmConnect Farmer API");

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FarmerDbContext>();
    if (db.Database.GetMigrations().Any()) await db.Database.MigrateAsync();
    else await db.Database.EnsureCreatedAsync();
    await FarmerSeeder.RunAsync(scope.ServiceProvider, app.Configuration);
}

app.UseMiddleware<ErrorMiddleware>();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { service = "FarmerAPI", status = "healthy" }));
app.Run();
