namespace FarmConnect.Data;

// A separate, small context for M4 so that the M1-M3 ApplicationDbContext stays untouched.
public class AiDbContext(DbContextOptions<AiDbContext> options) : DbContext(options)
{
    public DbSet<SellRecommendation> SellRecommendations => Set<SellRecommendation>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c) => c.Properties<decimal>().HavePrecision(18, 2);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<SellRecommendation>(e =>
        {
            e.ToTable("SellRecommendations");
            e.Property(x => x.DataUpTo).HasColumnType("date");
        });
    }

    // Safe to run on every start.
    public const string SchemaSql = @"
IF OBJECT_ID(N'dbo.SellRecommendations', N'U') IS NULL
BEGIN
  CREATE TABLE dbo.SellRecommendations(
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_SellRecommendations PRIMARY KEY,
    FarmerId nvarchar(450) NOT NULL CONSTRAINT FK_SellRecommendations_Users REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE,
    ProduceId int NOT NULL, ProduceName nvarchar(80) NULL,
    QuantityKg decimal(18,2) NOT NULL, FarmerLocation nvarchar(80) NULL, Market nvarchar(80) NULL,
    PricePerKg decimal(18,2) NOT NULL, GrossRevenue decimal(18,2) NOT NULL,
    TransportCost decimal(18,2) NULL, NetRevenue decimal(18,2) NULL,
    Trend nvarchar(20) NULL, SellingWindow nvarchar(80) NULL, Confidence nvarchar(10) NULL,
    Explanation nvarchar(1000) NULL, DataUpTo date NOT NULL, Channel nvarchar(10) NULL, CreatedAt datetime2 NOT NULL);
  CREATE INDEX IX_SellRecommendations_FarmerId_CreatedAt ON dbo.SellRecommendations(FarmerId, CreatedAt);
END";
}
