using FarmConnect.ProduceAPI.Services;
namespace FarmConnect.ProduceAPI.Controllers;

[ApiController, Route("api/bids"), Authorize]
public class BidsController(IBidService bids) : ApiBase
{
    [HttpGet("mine"), Authorize(Roles = AppRoles.Buyer)]
    public async Task<IActionResult> Mine() => Ok(await bids.GetBuyerBidsAsync(User.UserId()));

    /// <summary>Bids received on the logged-in farmer's listings. Optional ?status=Pending</summary>
    [HttpGet("received"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> Received([FromQuery] string status) => Ok(await bids.GetFarmerBidsAsync(User.UserId(), status));

    [HttpPut("{id:int}/accept"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> Accept(int id, CancellationToken ct) => Reply(await bids.AcceptAsync(User.UserId(), id, ct));

    [HttpPut("{id:int}/reject"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> Reject(int id) => Reply(await bids.RejectAsync(User.UserId(), id));

    [HttpPut("{id:int}/withdraw"), Authorize(Roles = AppRoles.Buyer)]
    public async Task<IActionResult> Withdraw(int id) => Reply(await bids.WithdrawAsync(User.UserId(), id));
}
