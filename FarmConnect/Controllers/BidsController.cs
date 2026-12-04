using FarmConnect.Filters;
namespace FarmConnect.Controllers;

[Authorize]
public class BidsController(IBidService bids, UserManager<ApplicationUser> um) : Controller
{
    string Uid => um.GetUserId(User);
    IActionResult Done(BidResult r, string action) { TempData[r.Ok ? "Ok" : "Error"] = r.Message; return RedirectToAction(action); }

    // ---- buyer
    [Authorize(Roles = "Buyer")]
    public async Task<IActionResult> Mine() { ViewBag.Enabled = bids.Enabled; return View(await bids.GetBuyerBidsAsync(Uid)); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer"), BiddingEnabled]
    public async Task<IActionResult> Place(int listingId, decimal amount, decimal quantity)
    {
        var r = await bids.SubmitAsync(Uid, listingId, amount, quantity);
        TempData[r.Ok ? "Ok" : "Error"] = r.Message;
        return r.Ok ? RedirectToAction(nameof(Mine)) : RedirectToAction("Details", "Market", new { id = listingId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer")]
    public async Task<IActionResult> Withdraw(int id) => Done(await bids.WithdrawAsync(Uid, id), nameof(Mine));

    // ---- farmer
    [Authorize(Roles = "Farmer")]
    public async Task<IActionResult> Manage() { ViewBag.Enabled = bids.Enabled; return View(await bids.GetBoardAsync(Uid)); }

    [Authorize(Roles = "Farmer")]
    public async Task<IActionResult> Setup(int id)
    {
        var l = await bids.GetOwnListingAsync(Uid, id);
        if (l == null) return NotFound();
        ViewBag.Enabled = bids.Enabled; return View(l);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer")]
    public async Task<IActionResult> Setup(int id, BidSetupVm vm)
    {
        var r = await bids.SaveSetupAsync(Uid, id, vm);
        TempData[r.Ok ? "Ok" : "Error"] = r.Message;
        return r.Ok ? RedirectToAction(nameof(Manage)) : RedirectToAction(nameof(Setup), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer"), BiddingEnabled]
    public async Task<IActionResult> Accept(int id) => Done(await bids.AcceptAsync(Uid, id), nameof(Manage));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer"), BiddingEnabled]
    public async Task<IActionResult> Reject(int id) => Done(await bids.RejectAsync(Uid, id), nameof(Manage));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer")]
    public async Task<IActionResult> Close(int id) => Done(await bids.CloseAsync(Uid, id), nameof(Manage));
}