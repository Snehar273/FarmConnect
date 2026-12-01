namespace FarmConnect.Controllers;

[Authorize]
public class OrdersController(IOrderService orders, ILogisticsService logistics, UserManager<ApplicationUser> um) : Controller
{
    public async Task<IActionResult> Index()
    {
        await orders.ExpireStaleAsync();
        var uid = um.GetUserId(User);
        var list = User.IsInRole("Farmer") ? await orders.GetFarmerOrdersAsync(uid)
                 : User.IsInRole("Buyer") ? await orders.GetBuyerOrdersAsync(uid)
                 : await orders.GetAllOrdersAsync();
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer")]
    public async Task<IActionResult> Place(int listingId, decimal quantity)
    {
        var r = await orders.PlaceOrderAsync(um.GetUserId(User), listingId, quantity);
        if (!r.Success) { TempData["Error"] = r.Error; return RedirectToAction("Details", "Market", new { id = listingId }); }
        TempData["Ok"] = $"Order {r.Order.OrderNo} placed. The farmer has 24 hours to accept it. We will tell you as soon as they reply.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer,Buyer")]
    public async Task<IActionResult> UpdateStatus(int id, OrderStatus status, string reason)
    {
        var r = await orders.UpdateStatusAsync(id, um.GetUserId(User), User.IsInRole("Farmer"), status, reason);
        if (r.NotFound) return NotFound();
        TempData[r.Ok ? "Ok" : "Error"] = r.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer")]
    public async Task<IActionResult> Handover(int id)
    {
        var r = await orders.HandoverAsync(id, um.GetUserId(User));
        if (r.NotFound) return NotFound();
        TempData[r.Ok ? "Ok" : "Error"] = r.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Farmer")]
    public async Task<IActionResult> SelfDeliver(int id)
    {
        var r = await logistics.SelfDeliverAsync(id, um.GetUserId(User));
        TempData[r.Ok ? "Ok" : "Error"] = r.Message;
        return RedirectToAction(nameof(Index));
    }
}