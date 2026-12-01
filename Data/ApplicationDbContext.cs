using FarmConnect.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FarmConnect.Data;

public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<FarmerProfile> FarmerProfiles => Set<FarmerProfile>();
    public DbSet<BuyerProfile> BuyerProfiles => Set<BuyerProfile>();
    public DbSet<Produce> ProduceItems => Set<Produce>();
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<PriceHistory> PriceHistories => Set<PriceHistory>();
    public DbSet<PriceHistoryView> PriceHistoryView => Set<PriceHistoryView>();
    public DbSet<SellingExpense> SellingExpenses => Set<SellingExpense>();
    public DbSet<LogisticsPartner> LogisticsPartners => Set<LogisticsPartner>();
    public DbSet<LogisticsBooking> LogisticsBookings => Set<LogisticsBooking>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();

    //m3
    public DbSet<Bid> Bids => Set<Bid>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Produce>().ToTable("Produce");

        // Price History
        b.Entity<PriceHistory>(e =>
        {
            e.ToTable("PriceHistory");

            e.Property(x => x.PriceDate)
                .HasColumnType("date");

            e.HasIndex(x => new { x.ProduceId, x.PriceDate });
            e.HasIndex(x => x.MarketName);

            e.HasOne(x => x.Produce)
                .WithMany()
                .HasForeignKey(x => x.ProduceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // SQL Price History View
        b.Entity<PriceHistoryView>()
            .HasNoKey()
            .ToView("vw_PriceHistory");

        // Listings
        b.Entity<Listing>(e =>
        {
            e.ToTable(t =>
                t.HasCheckConstraint(
                    "CK_Listings_Stock",
                    "[QuantityAvailable] >= 0"
                )
            );

            e.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            e.HasIndex(x => new { x.Status, x.ProduceId });
            e.HasIndex(x => x.Location);

            e.HasOne(x => x.Farmer)
                .WithMany()
                .HasForeignKey(x => x.FarmerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Produce)
                .WithMany()
                .HasForeignKey(x => x.ProduceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Orders
        b.Entity<Order>(e =>
        {
            e.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            e.HasIndex(x => x.OrderNo)
                .IsUnique();

            e.HasOne(x => x.Buyer)
                .WithMany()
                .HasForeignKey(x => x.BuyerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Farmer)
                .WithMany()
                .HasForeignKey(x => x.FarmerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Order Items
        b.Entity<OrderItem>()
            .HasOne(x => x.Listing)
            .WithMany()
            .HasForeignKey(x => x.ListingId)
            .OnDelete(DeleteBehavior.Restrict);

        // Selling Expenses
        b.Entity<SellingExpense>(e =>
        {
            e.HasOne(x => x.Order)
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.FarmerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ==================================
        // M2 - LOGISTICS BOOKING
        // ==================================

        b.Entity<LogisticsBooking>(e =>
        {
            e.HasKey(x => x.BookingId);

            e.Property(x => x.BookingStatus)
                .HasConversion<string>()
                .HasMaxLength(30);

            // One booking per order.
            e.HasOne(x => x.Order)
                .WithOne(x => x.Logistics)
                .HasForeignKey<LogisticsBooking>(x => x.OrderId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Partner)
                .WithMany()
                .HasForeignKey(x => x.LogisticsPartnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ==================================
        // M2 - OUTBOX EVENTS
        // ==================================

        b.Entity<OutboxEvent>(e =>
        {
            e.HasKey(x => x.EventId);

            e.Property(x => x.EventId)
                .ValueGeneratedNever();

            e.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });

    //m3
    b.Entity<Bid>(e =>
    {
        e.HasKey(x => x.BidId);
        e.Property(x => x.BidStatus).HasConversion<string>().HasMaxLength(20);
        e.HasOne(x => x.Listing).WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.Buyer).WithMany().HasForeignKey(x => x.BuyerId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.ListingId, x.BidStatus });
        e.HasIndex(x => x.OrderId).IsUnique().HasFilter("[OrderId] IS NOT NULL");                              // one order per accepted bid
        e.HasIndex(x => new { x.ListingId, x.BuyerId }).IsUnique().HasFilter("[BidStatus] = N'Pending'");      // one pending bid per buyer per listing
    });
    b.Entity<Notification>().HasIndex(x => new { x.UserId, x.IsRead });
    b.Entity<AuditLog>().HasIndex(x => x.At);
    }
}