using FarmConnect.ProduceAPI.Models;
namespace FarmConnect.ProduceAPI.Data;

public class ProduceDbContext(DbContextOptions<ProduceDbContext> options) : DbContext(options)
{
    public DbSet<Produce> ProduceItems => Set<Produce>();
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<Bid> Bids => Set<Bid>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c) => c.Properties<decimal>().HavePrecision(18, 2);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Produce>().ToTable("Produce");
        b.Entity<Listing>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_Listings_Stock", "[QuantityAvailable] >= 0"));
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.Status, x.ProduceId });
            e.HasIndex(x => x.FarmerId);
            e.HasIndex(x => x.Location);
            e.HasOne(x => x.Produce).WithMany().HasForeignKey(x => x.ProduceId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Bid>(e =>
        {
            e.HasKey(x => x.BidId);
            e.Property(x => x.BidStatus).HasConversion<string>().HasMaxLength(20);
            e.HasOne(x => x.Listing).WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ListingId, x.BidStatus });
            e.HasIndex(x => x.BuyerId);
            e.HasIndex(x => x.OrderId).IsUnique().HasFilter("[OrderId] IS NOT NULL");                          // one order per accepted bid
            e.HasIndex(x => new { x.ListingId, x.BuyerId }).IsUnique().HasFilter("[BidStatus] = N'Pending'");  // one pending bid per buyer per listing
        });
    }
}

public static class ProduceSeeder
{
    public static async Task RunAsync(ProduceDbContext db)
    {
        if (!await db.ProduceItems.AnyAsync())
        {
            db.ProduceItems.AddRange(
                new Produce { Name = "Tomato", Emoji = "🍅" }, new Produce { Name = "Onion", Emoji = "🧅" },
                new Produce { Name = "Potato", Emoji = "🥔" }, new Produce { Name = "Carrot", Emoji = "🥕" },
                new Produce { Name = "Rice", Emoji = "🌾" }, new Produce { Name = "Banana", Emoji = "🍌" });
            await db.SaveChangesAsync();
        }
        if (!await db.Listings.AnyAsync())
        {
            var tomato = await db.ProduceItems.FirstAsync(p => p.Name == "Tomato");
            db.Listings.Add(new Listing
            {
                FarmerId = DemoIds.Farmer, FarmerName = "Ravi Kumar", ProduceId = tomato.ProduceId, Variety = "Hybrid", Grade = "A",
                QuantityAvailable = 500, Unit = "kg", MinOrderQty = 50, PricePerUnit = 25, HarvestDate = DateTime.Today,
                Description = "Fresh farm tomatoes", Location = "Erode",
                IsBiddingEnabled = true, StartingBidPrice = 20, MinimumBidPrice = 20,
                BiddingStartAt = DateTime.UtcNow, BiddingEndAt = DateTime.UtcNow.AddDays(7)
            });
            await db.SaveChangesAsync();
        }
    }
}
