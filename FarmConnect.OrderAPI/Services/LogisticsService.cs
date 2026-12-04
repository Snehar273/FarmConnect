using FarmConnect.OrderAPI.Data;
using FarmConnect.OrderAPI.Models;
namespace FarmConnect.OrderAPI.Services;

public interface ILogisticsService
{
    Task<LogisticsBooking> BookForOrderAsync(int orderId, CancellationToken ct = default);
    Task<LogisticsBooking> GetBookingAsync(int bookingId);
    Task<LogisticsBooking> GetByOrderAsync(int orderId);
    Task<List<LogisticsPartner>> GetPartnersAsync();
    Task<(bool Ok, string Message)> AssignPartnerAsync(int bookingId, int partnerId);
    Task<(bool Ok, string Message)> AdvanceAsync(int bookingId, BookingStatus target);
}

// Ported from the MVC LogisticsService: same matching rules (area coverage, capacity, cheapest rate).
// Difference: pickup/delivery/quantity are read from the Order itself (this API cannot see listings or buyer profiles).
public class LogisticsService(OrderDbContext db) : ILogisticsService
{
    static readonly BookingStatus[] Flow = { BookingStatus.Assigned, BookingStatus.Confirmed, BookingStatus.PickedUp, BookingStatus.InTransit, BookingStatus.Delivered };

    static decimal? ToKg(decimal q, string unit) => (unit ?? "").ToLower() switch { "kg" => q, "quintal" => q * 100, "ton" => q * 1000, _ => null };

    static bool Covers(string areas, string place) =>
        !string.IsNullOrWhiteSpace(place) &&
        (areas ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                     .Any(a => place.Contains(a, StringComparison.OrdinalIgnoreCase));

    static bool Eligible(LogisticsPartner p, string pickup, string delivery, decimal kg) =>
        p.Status == "Active" && p.IsAvailable && p.CapacityKg >= kg && Covers(p.PickupAreas, pickup) && Covers(p.DeliveryAreas, delivery);

    public async Task<LogisticsBooking> BookForOrderAsync(int orderId, CancellationToken ct = default)
    {
        var existing = await db.LogisticsBookings.FirstOrDefaultAsync(x => x.OrderId == orderId, ct);
        if (existing != null) return existing;   // duplicate event => still ONE booking

        var o = await db.Orders.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == orderId, ct);
        if (o == null || o.Status != OrderStatus.Accepted) return null;   // transport only after acceptance
        var it = o.Items.FirstOrDefault();
        if (it == null) return null;

        var kg = ToKg(it.Quantity, it.Unit);
        var booking = new LogisticsBooking
        {
            OrderId = orderId, PickupLocation = o.PickupLocation, DeliveryLocation = o.DeliveryLocation, QuantityKg = kg
        };

        LogisticsPartner partner = null;
        if (kg == null) booking.Note = $"Unit '{it.Unit}' cannot be converted to kg - admin must assign a partner.";
        else if (string.IsNullOrWhiteSpace(o.DeliveryLocation)) booking.Note = "Buyer has no delivery location - admin must assign.";
        else
        {
            var all = await db.LogisticsPartners.AsNoTracking().ToListAsync(ct);
            partner = all.Where(p => Eligible(p, o.PickupLocation, o.DeliveryLocation, kg.Value)).OrderBy(p => p.RatePerKg).FirstOrDefault();
            if (partner == null) booking.Note = $"No active partner covers {o.PickupLocation} to {o.DeliveryLocation} for {kg.Value:0.##} kg.";
        }

        if (partner != null)
        {
            booking.LogisticsPartnerId = partner.LogisticsPartnerId;
            booking.BookingStatus = BookingStatus.Assigned;
            booking.EstimatedCost = Math.Round(kg.Value * partner.RatePerKg, 2);
            booking.Note = "Auto-assigned (estimate only).";
        }
        else booking.BookingStatus = BookingStatus.PendingAssignment;

        db.LogisticsBookings.Add(booking);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)   // unique OrderId: another worker created it first
        {
            db.Entry(booking).State = EntityState.Detached;
            return await db.LogisticsBookings.FirstAsync(x => x.OrderId == orderId, ct);
        }
        return booking;
    }

    public Task<LogisticsBooking> GetBookingAsync(int id) =>
        db.LogisticsBookings.AsNoTracking().Include(x => x.Partner).Include(x => x.Order).FirstOrDefaultAsync(x => x.BookingId == id);

    public Task<LogisticsBooking> GetByOrderAsync(int orderId) =>
        db.LogisticsBookings.AsNoTracking().Include(x => x.Partner).Include(x => x.Order).FirstOrDefaultAsync(x => x.OrderId == orderId);

    public Task<List<LogisticsPartner>> GetPartnersAsync() => db.LogisticsPartners.AsNoTracking().OrderBy(p => p.PartnerName).ToListAsync();

    public async Task<(bool Ok, string Message)> AssignPartnerAsync(int bookingId, int partnerId)
    {
        var bk = await db.LogisticsBookings.FirstOrDefaultAsync(x => x.BookingId == bookingId);
        var p = await db.LogisticsPartners.FindAsync(partnerId);
        if (bk == null || p == null) return (false, "Booking or partner not found.");
        if (bk.BookingStatus is BookingStatus.Cancelled or BookingStatus.Delivered) return (false, "This booking is closed.");
        if (p.Status != "Active" || !p.IsAvailable) return (false, "Partner is not available.");
        if (bk.QuantityKg.HasValue && (p.CapacityKg < bk.QuantityKg.Value || !Covers(p.PickupAreas, bk.PickupLocation) || !Covers(p.DeliveryAreas, bk.DeliveryLocation)))
            return (false, "Partner does not cover this route or lacks capacity.");
        bk.LogisticsPartnerId = p.LogisticsPartnerId;
        bk.BookingStatus = BookingStatus.Assigned;
        bk.UpdatedAt = DateTime.UtcNow;
        bk.EstimatedCost = bk.QuantityKg.HasValue ? Math.Round(bk.QuantityKg.Value * p.RatePerKg, 2) : null;
        bk.Note = "Assigned by admin (estimate only).";
        await db.SaveChangesAsync();
        return (true, $"Assigned to {p.PartnerName}.");
    }

    // Delivery tracking: moves a booking one step forward (Assigned -> Confirmed -> PickedUp -> InTransit -> Delivered).
    public async Task<(bool Ok, string Message)> AdvanceAsync(int bookingId, BookingStatus target)
    {
        var bk = await db.LogisticsBookings.FirstOrDefaultAsync(x => x.BookingId == bookingId);
        if (bk == null) return (false, "Booking not found.");
        var cur = Array.IndexOf(Flow, bk.BookingStatus);
        var next = Array.IndexOf(Flow, target);
        if (cur < 0) return (false, $"Booking is {bk.BookingStatus}; assign a partner first or it is closed.");
        if (next != cur + 1) return (false, $"From {bk.BookingStatus} the only next step is {(cur + 1 < Flow.Length ? Flow[cur + 1].ToString() : "none")}.");
        bk.BookingStatus = target;
        bk.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return (true, $"Booking is now {target}.");
    }
}
