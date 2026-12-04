using FarmConnect.FarmerAPI.Dtos;
using FarmConnect.FarmerAPI.Services;
namespace FarmConnect.FarmerAPI.Controllers;

[ApiController, Route("api/buyers"), Authorize]
public class BuyersController(IFarmerService svc) : ApiBase
{
    [HttpGet("me"), Authorize(Roles = AppRoles.Buyer)]
    public async Task<IActionResult> Me()
    {
        var p = await svc.GetBuyerAsync(User.UserId());
        return p == null ? Fail(404, "Buyer profile not found.") : Ok(p);
    }

    [HttpPut("me"), Authorize(Roles = AppRoles.Buyer)]
    public async Task<IActionResult> UpdateMe(UpdateBuyerProfileDto dto)
    {
        var p = await svc.UpdateBuyerAsync(User.UserId(), dto);
        return p == null ? Fail(404, "Buyer profile not found.") : Ok(p);
    }

    [HttpGet("{userId}"), Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ById(string userId)
    {
        var p = await svc.GetBuyerAsync(userId);
        return p == null ? Fail(404, "Buyer profile not found.") : Ok(p);
    }
}
