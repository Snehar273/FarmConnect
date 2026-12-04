using FarmConnect.FarmerAPI.Models;
namespace FarmConnect.FarmerAPI.Data;

public static class FarmerSeeder
{
    public static async Task RunAsync(IServiceProvider sp, IConfiguration cfg)
    {
        var rm = sp.GetRequiredService<RoleManager<IdentityRole>>();
        var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var db = sp.GetRequiredService<FarmerDbContext>();

        foreach (var r in new[] { AppRoles.Farmer, AppRoles.Buyer, AppRoles.Admin })
            if (!await rm.RoleExistsAsync(r)) await rm.CreateAsync(new IdentityRole(r));

        async Task Make(string id, string email, string name, string pwd, string role, string phone, string farm, string place)
        {
            if (await um.FindByEmailAsync(email) != null) return;
            var u = new ApplicationUser { Id = id, UserName = email, Email = email, EmailConfirmed = true, FullName = name, PhoneNumber = phone };
            var res = await um.CreateAsync(u, pwd);
            if (!res.Succeeded) throw new InvalidOperationException("Seed user failed: " + string.Join("; ", res.Errors.Select(e => e.Description)));
            await um.AddToRoleAsync(u, role);
            if (role == AppRoles.Farmer) db.FarmerProfiles.Add(new FarmerProfile { UserId = id, FarmName = farm, Location = place });
            if (role == AppRoles.Buyer) db.BuyerProfiles.Add(new BuyerProfile { UserId = id, Address = place });
            await db.SaveChangesAsync();
        }

        await Make(DemoIds.Admin, "admin@farmconnect.com", "Administrator", cfg["Seed:AdminPassword"] ?? "Admin@12345", AppRoles.Admin, "9000000000", null, null);
        await Make(DemoIds.Farmer, "farmer@demo.com", "Ravi Kumar", "Demo@12345", AppRoles.Farmer, "9123456789", "Ravi Farms", "Erode");
        await Make(DemoIds.Buyer, "buyer@demo.com", "Priya Traders", "Demo@12345", AppRoles.Buyer, "9123456780", null, "Salem");
    }
}
