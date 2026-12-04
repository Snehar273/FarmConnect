using FarmConnect.FarmerAPI.Dtos;
using FarmConnect.FarmerAPI.Services;
namespace FarmConnect.FarmerAPI.Controllers;

[ApiController, Route("api/farmers"), Authorize]
public class FarmersController(IFarmerService svc) : ApiBase
{
    [HttpGet("me"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> Me()
    {
        var p = await svc.GetFarmerAsync(User.UserId());
        return p == null ? Fail(404, "Farmer profile not found.") : Ok(p);
    }

    [HttpPut("me"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> UpdateMe(UpdateFarmerProfileDto dto)
    {
        var p = await svc.UpdateFarmerAsync(User.UserId(), dto);   // id comes from the token, never from the body
        return p == null ? Fail(404, "Farmer profile not found.") : Ok(p);
    }

    [HttpGet("{userId}"), Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ById(string userId)
    {
        var p = await svc.GetFarmerAsync(userId);
        return p == null ? Fail(404, "Farmer profile not found.") : Ok(p);
    }
}
