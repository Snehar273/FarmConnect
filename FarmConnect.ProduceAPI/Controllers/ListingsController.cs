using FarmConnect.ProduceAPI.Dtos;
using FarmConnect.ProduceAPI.Services;
namespace FarmConnect.ProduceAPI.Controllers;

[ApiController, Authorize]
public class ListingsController(IListingService listings, IBidService bids) : ApiBase
{
    /// <summary>Produce catalogue (use a produceId from here when creating a listing).</summary>
    [HttpGet("api/produce")]
    public async Task<IActionResult> Produce() => Ok(await listings.GetProduceAsync());

    [HttpGet("api/listings")]
    public async Task<IActionResult> Search([FromQuery] ListingQuery q) => Ok(await listings.SearchAsync(q));

    [HttpGet("api/listings/mine"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> Mine() => Ok(await listings.GetMineAsync(User.UserId()));

    [HttpGet("api/listings/{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var l = await listings.GetAsync(id);
        return l == null ? Fail(404, "Listing not found.") : Ok(l);
    }

    [HttpPost("api/listings"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> Create(CreateListingDto dto)
    {
        var r = await listings.CreateAsync(User.UserId(), User.DisplayName(), dto);   // farmer id comes from the token
        return r.Ok ? Created($"/api/listings/{r.Value.Id}", r.Value) : Reply(r);
    }

    [HttpPut("api/listings/{id:int}"), Authorize(Roles = AppRoles.Farmer)]
    public async Task<IActionResult> Update(int id, UpdateListingDto dto) => Reply(await listings.UpdateAsync(User.UserId(), id, dto));

    [HttpPost("api/listings/{id:int}/bids"), Authorize(Roles = AppRoles.Buyer)]
    public async Task<IActionResult> SubmitBid(int id, SubmitBidDto dto)
    {
        var r = await bids.SubmitAsync(User.UserId(), User.Location(), id, dto);
        return r.Ok ? Created($"/api/bids/{r.Value.BidId}", r.Value) : Reply(r);
    }
}
