using System.ComponentModel.DataAnnotations;
namespace FarmConnect.ProduceAPI.Models;

public enum ListingStatus { Active, Inactive, SoldOut }
public enum BidStatus { Pending, Accepted, Rejected, Withdrawn, Expired, Cancelled }

public class Produce
{
    public int ProduceId { get; set; }
    [Required, StringLength(80)] public string Name { get; set; }
    [StringLength(8)] public string Emoji { get; set; } = "🌿";
}

public class Listing
{
    public int Id { get; set; }
    [Required] public string FarmerId { get; set; }            // user id from Farmer API (no cross-DB FK)
    [StringLength(100)] public string FarmerName { get; set; } // copied from the token for display
    public int ProduceId { get; set; }
    public Produce Produce { get; set; }
    [StringLength(80)] public string Variety { get; set; }
    [Required, StringLength(1)] public string Grade { get; set; } = "A";
    public decimal QuantityAvailable { get; set; }
    public decimal QuantitySold { get; set; }
    [Required, StringLength(20)] public string Unit { get; set; } = "kg";
    public decimal MinOrderQty { get; set; }
    public decimal PricePerUnit { get; set; }
    public DateTime HarvestDate { get; set; }
    [StringLength(500)] public string Description { get; set; }
    [Required, StringLength(80)] public string Location { get; set; }
    public ListingStatus Status { get; set; } = ListingStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsBiddingEnabled { get; set; }
    public decimal? StartingBidPrice { get; set; }
    public decimal? MinimumBidPrice { get; set; }
    public DateTime? BiddingStartAt { get; set; }   // UTC
    public DateTime? BiddingEndAt { get; set; }     // UTC
}

public class Bid
{
    public int BidId { get; set; }
    public int ListingId { get; set; }
    public Listing Listing { get; set; }
    [Required] public string BuyerId { get; set; }  // user id from Farmer API
    public decimal BidAmount { get; set; }
    public decimal RequestedQuantity { get; set; }
    public BidStatus BidStatus { get; set; } = BidStatus.Pending;
    public int? OrderId { get; set; }                // id in the Order API (no cross-DB FK)
    [StringLength(200)] public string DeliveryLocation { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
