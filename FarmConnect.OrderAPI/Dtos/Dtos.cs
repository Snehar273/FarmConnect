using System.ComponentModel.DataAnnotations;
using FarmConnect.OrderAPI.Models;
namespace FarmConnect.OrderAPI.Dtos;

public class OrderItemDto
{
    public int ListingId { get; set; }
    public string ProduceName { get; set; }
    public string Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal AgreedUnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public class LogisticsBookingDto
{
    public int BookingId { get; set; }
    public int OrderId { get; set; }
    public string OrderNo { get; set; }
    public string Status { get; set; }
    public string PartnerName { get; set; }
    public string PartnerContact { get; set; }
    public string VehicleType { get; set; }
    public string PickupLocation { get; set; }
    public string DeliveryLocation { get; set; }
    public decimal? QuantityKg { get; set; }
    public decimal? EstimatedCost { get; set; }
    public string Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class OrderDto
{
    public int Id { get; set; }
    public string OrderNo { get; set; }
    public string Status { get; set; }
    public string BuyerId { get; set; }
    public string FarmerId { get; set; }
    public decimal TotalAmount { get; set; }
    public string PickupLocation { get; set; }
    public string DeliveryLocation { get; set; }
    public string StatusNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<OrderItemDto> Items { get; set; } = new();
    public LogisticsBookingDto Logistics { get; set; }   // null until the outbox processor has created the booking
}

public class UpdateBookingStatusDto
{
    [Required] public string Status { get; set; }   // Confirmed | PickedUp | InTransit | Delivered
}

public static class Mapper
{
    static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);

    public static LogisticsBookingDto ToDto(LogisticsBooking b, string orderNo) => new()
    {
        BookingId = b.BookingId, OrderId = b.OrderId, OrderNo = orderNo, Status = b.BookingStatus.ToString(),
        PartnerName = b.Partner?.PartnerName, PartnerContact = b.Partner?.ContactNumber, VehicleType = b.Partner?.VehicleType,
        PickupLocation = b.PickupLocation, DeliveryLocation = b.DeliveryLocation, QuantityKg = b.QuantityKg,
        EstimatedCost = b.EstimatedCost, Note = b.Note, CreatedAt = Utc(b.CreatedAt), UpdatedAt = Utc(b.UpdatedAt)
    };

    public static OrderDto ToDto(Order o) => new()
    {
        Id = o.Id, OrderNo = o.OrderNo, Status = o.Status.ToString(), BuyerId = o.BuyerId, FarmerId = o.FarmerId,
        TotalAmount = o.TotalAmount, PickupLocation = o.PickupLocation, DeliveryLocation = o.DeliveryLocation,
        StatusNote = o.StatusNote, CreatedAt = Utc(o.CreatedAt),
        Items = o.Items.Select(i => new OrderItemDto
        {
            ListingId = i.ListingId, ProduceName = i.ProduceName, Unit = i.Unit, Quantity = i.Quantity,
            AgreedUnitPrice = i.AgreedUnitPrice, LineTotal = Math.Round(i.Quantity * i.AgreedUnitPrice, 2)
        }).ToList(),
        Logistics = o.Logistics == null ? null : ToDto(o.Logistics, o.OrderNo)
    };
}
