using System.ComponentModel.DataAnnotations;
namespace FarmConnect.OrderAPI.Models;

public enum OrderStatus { Placed, Accepted, Rejected, Completed, Cancelled, Expired }
public enum BookingStatus { PendingAssignment, Assigned, Confirmed, PickedUp, InTransit, Delivered, Failed, Cancelled }
public enum OutboxStatus { Pending, Processing, Processed, Failed }

public class Order
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string OrderNo { get; set; }
    [StringLength(50)] public string ExternalRef { get; set; }   // idempotency key, e.g. "bid-12"
    [Required] public string BuyerId { get; set; }                // ids from the Farmer API (no cross-DB FK)
    [Required] public string FarmerId { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Placed;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public decimal TotalAmount { get; set; }
    [StringLength(80)] public string PickupLocation { get; set; }
    [StringLength(200)] public string DeliveryLocation { get; set; }
    [StringLength(300)] public string StatusNote { get; set; }
    public List<OrderItem> Items { get; set; } = new();
    public LogisticsBooking Logistics { get; set; }
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; }
    public int ListingId { get; set; }                            // id in the Produce API (no cross-DB FK)
    [StringLength(120)] public string ProduceName { get; set; }
    [StringLength(20)] public string Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal AgreedUnitPrice { get; set; }
}

public class LogisticsPartner
{
    public int LogisticsPartnerId { get; set; }
    [Required, StringLength(100)] public string PartnerName { get; set; }
    [StringLength(15)] public string ContactNumber { get; set; }
    [StringLength(300)] public string PickupAreas { get; set; }
    [StringLength(300)] public string DeliveryAreas { get; set; }
    [StringLength(50)] public string VehicleType { get; set; }
    public decimal CapacityKg { get; set; }
    public decimal RatePerKg { get; set; }
    public bool IsAvailable { get; set; } = true;
    [StringLength(20)] public string Status { get; set; } = "Active";
}

public class LogisticsBooking
{
    public int BookingId { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; }
    public int? LogisticsPartnerId { get; set; }
    public LogisticsPartner Partner { get; set; }
    [StringLength(80)] public string PickupLocation { get; set; }
    [StringLength(200)] public string DeliveryLocation { get; set; }
    public decimal? QuantityKg { get; set; }
    public decimal? EstimatedCost { get; set; }
    public BookingStatus BookingStatus { get; set; } = BookingStatus.PendingAssignment;
    [StringLength(300)] public string Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class OutboxEvent
{
    public Guid EventId { get; set; }
    [Required, StringLength(60)] public string EventType { get; set; }
    [Required] public string Payload { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;
    public int RetryCount { get; set; }
    [StringLength(500)] public string ErrorMessage { get; set; }
}

public record OrderAcceptedEvent(int OrderId, string OrderNo);
