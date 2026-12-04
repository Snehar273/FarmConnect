using FarmConnect.OrderAPI.Dtos;
using FarmConnect.OrderAPI.Models;
using FarmConnect.OrderAPI.Services;
namespace FarmConnect.OrderAPI.Controllers;

[ApiController, Route("api/logistics"), Authorize]
public class LogisticsController(ILogisticsService svc) : ApiBase
{
    bool CanSee(Order o) => User.IsInRole(AppRoles.Admin) || o.BuyerId == User.UserId() || o.FarmerId == User.UserId();

    /// <summary>Booking and delivery status (buyer, farmer of the order, or admin).</summary>
    [HttpGet("bookings/{id:int}")]
    public async Task<IActionResult> GetBooking(int id)
    {
        var b = await svc.GetBookingAsync(id);
        if (b == null) return Fail(404, "Booking not found.");
        return CanSee(b.Order) ? Ok(Mapper.ToDto(b, b.Order.OrderNo)) : Fail(403, "This booking does not belong to you.");
    }

    [HttpGet("orders/{orderId:int}")]
    public async Task<IActionResult> GetByOrder(int orderId)
    {
        var b = await svc.GetByOrderAsync(orderId);
        if (b == null) return Fail(404, "No booking yet for this order (it is created a few seconds after acceptance).");
        return CanSee(b.Order) ? Ok(Mapper.ToDto(b, b.Order.OrderNo)) : Fail(403, "This booking does not belong to you.");
    }

    [HttpGet("partners"), Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Partners() => Ok(await svc.GetPartnersAsync());

    [HttpPut("bookings/{id:int}/assign/{partnerId:int}"), Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Assign(int id, int partnerId)
    {
        var (ok, msg) = await svc.AssignPartnerAsync(id, partnerId);
        return ok ? Ok(new { message = msg }) : Fail(409, msg);
    }

    [HttpPut("bookings/{id:int}/status"), Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Advance(int id, UpdateBookingStatusDto dto)
    {
        if (!Enum.TryParse<BookingStatus>(dto.Status, true, out var target)) return Fail(400, "Unknown status.");
        var (ok, msg) = await svc.AdvanceAsync(id, target);
        return ok ? Ok(new { message = msg }) : Fail(409, msg);
    }
}
