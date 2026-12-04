using System.ComponentModel.DataAnnotations;
namespace FarmConnect.Models;

public record PricePoint(DateTime Date, decimal Price);

public record MarketStat(
    string Market, decimal? Average7Days, decimal Average30Days, decimal Highest, decimal Lowest,
    decimal BestModal, decimal LatestPrice, decimal? ChangePercent, string Trend, int DaysOfData,
    List<PricePoint> Series);

public record MarketAnalysis(
    int ProduceId, string Produce, string Emoji, DateTime? DataUpTo, int DataAgeDays,
    bool IsSampleData, int SkippedRecords, string Unit, List<MarketStat> Markets);

public record TransportQuote(string Partner, decimal Cost);
public record Reason(string Icon, string Text);

public record MarketOption(
    int Rank, string Market, decimal PricePerKg, decimal GrossRevenue, decimal? TransportCost,
    string TransportPartner, decimal? NetRevenue, string Trend, decimal? ChangePercent,
    decimal Average30Days, decimal Highest, decimal Lowest, decimal BestModal, int DaysOfData);

public record Recommendation(
    int ProduceId, string Produce, string Emoji, decimal QuantityKg, string FarmerLocation,
    string Market, decimal PricePerKg, decimal BestRecordedPrice, string Trend, decimal? ChangePercent,
    string SellingWindow, string SellingTip, decimal GrossRevenue, decimal? TransportCost,
    string TransportPartner, decimal? NetRevenue, string Confidence, int ConfidenceScore,
    List<Reason> Reasons, List<string> Warnings, List<MarketOption> Options,
    DateTime DataUpTo, int DataAgeDays, bool IsSampleData);

public class SellRecommendation
{
    public int Id { get; set; }
    [Required, StringLength(450)] public string FarmerId { get; set; }
    public int ProduceId { get; set; }
    [StringLength(80)] public string ProduceName { get; set; }
    public decimal QuantityKg { get; set; }
    [StringLength(80)] public string FarmerLocation { get; set; }
    [StringLength(80)] public string Market { get; set; }
    public decimal PricePerKg { get; set; }
    public decimal GrossRevenue { get; set; }
    public decimal? TransportCost { get; set; }
    public decimal? NetRevenue { get; set; }
    [StringLength(20)] public string Trend { get; set; }
    [StringLength(80)] public string SellingWindow { get; set; }
    [StringLength(10)] public string Confidence { get; set; }
    [StringLength(1000)] public string Explanation { get; set; }
    public DateTime DataUpTo { get; set; }
    [StringLength(10)] public string Channel { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class AdvisorVm
{
    public List<Produce> Produce { get; set; } = new();
    public List<string> Locations { get; set; } = new();
    public int? ProduceId { get; set; }
    public decimal Quantity { get; set; } = 100;
    public string Location { get; set; }
    public Recommendation Result { get; set; }
    /// <summary>JSON for the price chart (built by the server with HTML-safe escaping).</summary>
    public string Chart { get; set; }
    public string Error { get; set; }
    public List<SellRecommendation> Saved { get; set; } = new();
}
