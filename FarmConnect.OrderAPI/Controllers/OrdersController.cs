using FarmConnect.OrderAPI.Services;
namespace FarmConnect.OrderAPI.Controllers;

[ApiController, Route("api/orders"), Authorize]
public class OrdersController(IOrderService orders) : ApiBase
{
    /// <summary>Orders of the logged-in buyer.</summary>
    [HttpGet("my"), Authorize(Roles = AppRoles.Buyer)]
    public async Task<IActionResult> My() => Ok(await orders.GetBuyerOrdersAsync(User.UserId()));

    /// <summary>Orders received by the logged-in farmer.</summary>
    [HttpGet("received"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> Received() => Ok(await orders.GetFarmerOrdersAsync(User.UserId()));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var o = await orders.GetAsync(id);
        if (o == null) return Fail(404, "Order not found.");
        var uid = User.UserId();
        if (!User.IsInRole(AppRoles.Admin) && o.BuyerId != uid && o.FarmerId != uid) return Fail(403, "This order does not belong to you.");
        return Ok(o);
    }

    /// <summary>Service-to-service only (Produce API, header X-Internal-Key). Creates the order for an accepted bid. Idempotent.</summary>
    [HttpPost("internal"), AllowAnonymous, InternalApiKey]
    public async Task<IActionResult> CreateInternal(InternalCreateOrderDto dto, CancellationToken ct)
    {
        var r = await orders.CreateFromBidAsync(dto, ct);
        return r.AlreadyExisted ? Ok(r) : StatusCode(201, r);
    }
}
