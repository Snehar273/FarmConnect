using FarmConnect.FarmerAPI.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
namespace FarmConnect.FarmerAPI.Data;

public class FarmerDbContext(DbContextOptions<FarmerDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<FarmerProfile> FarmerProfiles => Set<FarmerProfile>();
    public DbSet<BuyerProfile> BuyerProfiles => Set<BuyerProfile>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<FarmerProfile>(e =>
        {
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<BuyerProfile>(e =>
        {
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
