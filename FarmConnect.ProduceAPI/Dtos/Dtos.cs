using System.ComponentModel.DataAnnotations;
using FarmConnect.ProduceAPI.Models;
namespace FarmConnect.ProduceAPI.Dtos;

public class CreateListingDto
{
    [Range(1, int.MaxValue)] public int ProduceId { get; set; }
    [StringLength(80)] public string Variety { get; set; }
    [Required, RegularExpression("^[ABC]$", ErrorMessage = "Grade must be A, B or C.")] public string Grade { get; set; }
    [Range(0.01, 1000000)] public decimal QuantityAvailable { get; set; }
    [Required, RegularExpression("^(kg|quintal|ton)$", ErrorMessage = "Unit must be kg, quintal or ton (lower case).")] public string Unit { get; set; }
    [Range(0.01, 1000000)] public decimal MinOrderQty { get; set; }
    [Range(0.01, 1000000)] public decimal PricePerUnit { get; set; }
    public DateTime? HarvestDate { get; set; }
    [StringLength(500)] public string Description { get; set; }
    [Required, StringLength(80)] public string Location { get; set; }
    // optional bidding set-up
    public bool IsBiddingEnabled { get; set; }
    public decimal? StartingBidPrice { get; set; }
    public decimal? MinimumBidPrice { get; set; }
    [Range(1, 720)] public int? BiddingDurationHours { get; set; }
}

public class UpdateListingDto
{
    [Range(0.01, 1000000)] public decimal? PricePerUnit { get; set; }
    [Range(0.01, 1000000)] public decimal? QuantityAvailable { get; set; }
    [Range(0.01, 1000000)] public decimal? MinOrderQty { get; set; }
    [StringLength(500)] public string Description { get; set; }
}

public class ListingQuery
{
    public string Q { get; set; }
    public string Grade { get; set; }
    public string Location { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string Sort { get; set; }          // low | high | (newest)
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class ListingDto
{
    public int Id { get; set; }
    public string FarmerId { get; set; }
    public string FarmerName { get; set; }
    public int ProduceId { get; set; }
    public string ProduceName { get; set; }
    public string Emoji { get; set; }
    public string Variety { get; set; }
    public string Grade { get; set; }
    public decimal QuantityAvailable { get; set; }
    public string Unit { get; set; }
    public decimal MinOrderQty { get; set; }
    public decimal PricePerUnit { get; set; }
    public DateTime HarvestDate { get; set; }
    public string Description { get; set; }
    public string Location { get; set; }
    public string Status { get; set; }
    public bool IsBiddingEnabled { get; set; }
    public bool IsBiddingOpen { get; set; }
    public decimal? StartingBidPrice { get; set; }
    public decimal? MinimumBidPrice { get; set; }
    public DateTime? BiddingStartAt { get; set; }
    public DateTime? BiddingEndAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PagedResult<T>
{
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<T> Items { get; set; } = new();
}

public class SubmitBidDto
{
    [Range(0.01, 1000000)] public decimal BidAmount { get; set; }
    [Range(0.01, 1000000)] public decimal RequestedQuantity { get; set; }
    /// <summary>Optional. Defaults to the delivery address in your profile (taken from your token).</summary>
    [StringLength(200)] public string DeliveryLocation { get; set; }
}

public class BidDto
{
    public int BidId { get; set; }
    public int ListingId { get; set; }
    public string ProduceName { get; set; }
    public string BuyerId { get; set; }
    public decimal BidAmount { get; set; }
    public decimal RequestedQuantity { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; }
    public int? OrderId { get; set; }
    public string DeliveryLocation { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public static class Mapper
{
    static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    static DateTime? Utc(DateTime? d) => d.HasValue ? Utc(d.Value) : null;

    public static ListingDto ToDto(Listing l)
    {
        var now = DateTime.UtcNow;
        return new ListingDto
        {
            Id = l.Id, FarmerId = l.FarmerId, FarmerName = l.FarmerName, ProduceId = l.ProduceId,
            ProduceName = l.Produce?.Name, Emoji = l.Produce?.Emoji, Variety = l.Variety, Grade = l.Grade,
            QuantityAvailable = l.QuantityAvailable, Unit = l.Unit, MinOrderQty = l.MinOrderQty, PricePerUnit = l.PricePerUnit,
            HarvestDate = l.HarvestDate, Description = l.Description, Location = l.Location, Status = l.Status.ToString(),
            IsBiddingEnabled = l.IsBiddingEnabled,
            IsBiddingOpen = l.IsBiddingEnabled && l.Status == ListingStatus.Active && l.BiddingEndAt > now && (l.BiddingStartAt == null || l.BiddingStartAt <= now),
            StartingBidPrice = l.StartingBidPrice, MinimumBidPrice = l.MinimumBidPrice,
            BiddingStartAt = Utc(l.BiddingStartAt), BiddingEndAt = Utc(l.BiddingEndAt), CreatedAt = Utc(l.CreatedAt)
        };
    }

    public static BidDto ToDto(Bid b) => new()
    {
        BidId = b.BidId, ListingId = b.ListingId, ProduceName = b.Listing?.Produce?.Name, BuyerId = b.BuyerId,
        BidAmount = b.BidAmount, RequestedQuantity = b.RequestedQuantity, Total = Math.Round(b.BidAmount * b.RequestedQuantity, 2),
        Status = b.BidStatus.ToString(), OrderId = b.OrderId, DeliveryLocation = b.DeliveryLocation,
        CreatedAt = Utc(b.CreatedAt), UpdatedAt = Utc(b.UpdatedAt)
    };
}
