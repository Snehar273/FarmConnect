using System.ComponentModel.DataAnnotations;
namespace FarmConnect.Models;

public enum BidStatus { Pending, Accepted, Rejected, Withdrawn, Expired, Cancelled }
public class BiddingOptions { public bool Enabled { get; set; } }

public class Bid
{
    public int BidId { get; set; }
    public int ListingId { get; set; }
    public Listing Listing { get; set; }
    public string BuyerId { get; set; }
    public ApplicationUser Buyer { get; set; }
    public decimal BidAmount { get; set; }
    public decimal RequestedQuantity { get; set; }
    public BidStatus BidStatus { get; set; } = BidStatus.Pending;
    public int? OrderId { get; set; }
    public Order Order { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
public class Notification
{
    public int Id { get; set; }
    [Required] public string UserId { get; set; }
    [Required, StringLength(300)] public string Message { get; set; }
    [StringLength(200)] public string Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
public class AuditLog
{
    public int Id { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    [StringLength(450)] public string ActorId { get; set; }
    [Required, StringLength(80)] public string Action { get; set; }
    [StringLength(60)] public string Entity { get; set; }
    [StringLength(60)] public string EntityId { get; set; }
    [StringLength(300)] public string Details { get; set; }
}
public class BidSetupVm
{
    public bool IsBiddingEnabled { get; set; }
    public decimal? StartingBidPrice { get; set; }
    public decimal? MinimumBidPrice { get; set; }
    public DateTime? BiddingStartAt { get; set; }   // entered as local time
    public DateTime? BiddingEndAt { get; set; }
}
public class BidPanelVm
{
    public Listing Listing { get; set; }
    public bool Auth { get; set; }
    public bool IsBuyer { get; set; }
    public bool IsOwner { get; set; }
    public bool NotStarted { get; set; }
    public int Pending { get; set; }
    public decimal MinBid { get; set; }
    public Bid Mine { get; set; }
}
public static class Tz   // bids store UTC; people see local time
{
    public static DateTime? ToUtc(DateTime? local) => local.HasValue ? TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local.Value, DateTimeKind.Unspecified), TimeZoneInfo.Local) : (DateTime?)null;
    public static DateTime LocalOf(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.Local);
    public static string Iso(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("o");
    public static string Show(DateTime? utc) => utc.HasValue ? LocalOf(utc.Value).ToString("dd MMM, hh:mm tt") : "—";
}