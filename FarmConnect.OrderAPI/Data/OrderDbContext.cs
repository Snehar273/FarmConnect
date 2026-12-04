using FarmConnect.OrderAPI.Models;
namespace FarmConnect.OrderAPI.Data;

public class OrderDbContext(DbContextOptions<OrderDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<LogisticsPartner> LogisticsPartners => Set<LogisticsPartner>();
    public DbSet<LogisticsBooking> LogisticsBookings => Set<LogisticsBooking>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c) => c.Properties<decimal>().HavePrecision(18, 2);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Order>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.OrderNo).IsUnique();
            e.HasIndex(x => x.BuyerId);
            e.HasIndex(x => x.FarmerId);
            e.HasIndex(x => x.ExternalRef).IsUnique().HasFilter("[ExternalRef] IS NOT NULL");   // duplicate-order guard
        });
        b.Entity<OrderItem>().HasOne(x => x.Order).WithMany(x => x.Items).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<LogisticsBooking>(e =>
        {
            e.HasKey(x => x.BookingId);
            e.Property(x => x.BookingStatus).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.Order).WithOne(x => x.Logistics).HasForeignKey<LogisticsBooking>(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);   // one booking per order
            e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.LogisticsPartnerId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<OutboxEvent>(e =>
        {
            e.HasKey(x => x.EventId);
            e.Property(x => x.EventId).ValueGeneratedNever();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });
    }
}

public static class OrderSeeder
{
    public static async Task RunAsync(OrderDbContext db)
    {
        if (await db.LogisticsPartners.AnyAsync()) return;   // illustrative DEMO partners, not real businesses
        db.LogisticsPartners.AddRange(
            new LogisticsPartner { PartnerName = "Erode Fresh Transport", ContactNumber = "9000000001", PickupAreas = "Erode", DeliveryAreas = "Erode, Salem, Coimbatore", VehicleType = "Mini Truck", CapacityKg = 1000, RatePerKg = 4.5m },
            new LogisticsPartner { PartnerName = "Kongu Agro Logistics", ContactNumber = "9000000002", PickupAreas = "Erode, Tiruppur", DeliveryAreas = "Erode, Tiruppur, Coimbatore, Salem", VehicleType = "Lorry", CapacityKg = 2000, RatePerKg = 3.8m },
            new LogisticsPartner { PartnerName = "GreenRoute Delivery", ContactNumber = "9000000003", PickupAreas = "Salem, Namakkal", DeliveryAreas = "Salem, Namakkal, Erode", VehicleType = "Pickup Van", CapacityKg = 750, RatePerKg = 4.2m },
            new LogisticsPartner { PartnerName = "Coimbatore Cargo", ContactNumber = "9000000004", PickupAreas = "Coimbatore", DeliveryAreas = "Coimbatore, Salem, Erode, Tiruppur", VehicleType = "Mini Truck", CapacityKg = 1200, RatePerKg = 4.0m });
        await db.SaveChangesAsync();
    }
}
