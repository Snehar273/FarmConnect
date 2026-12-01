namespace FarmConnect.Controllers;

[Authorize(Roles = "Admin")]
public class ResetController(ApplicationDbContext db, UserManager<ApplicationUser> um) : Controller
{
    public async Task<IActionResult> Index()
    {
        var since = DateTime.UtcNow.AddDays(-3);
        var all = await db.AuditLogs.AsNoTracking().Where(a => a.Action == "PasswordResetRequested" && a.At >= since).OrderByDescending(a => a.At).ToListAsync();
        var reqs = all.GroupBy(a => a.EntityId).Select(g => g.First()).Take(20).ToList();
        var ids = reqs.Select(a => a.EntityId).ToList();
        ViewBag.Names = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
        return View(reqs);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Link(string id)
    {
        var u = await um.FindByIdAsync(id);
        if (u == null || await um.IsInRoleAsync(u, "Admin")) { TempData["Error"] = "A link cannot be created for this account."; return RedirectToAction(nameof(Index)); }
        var token = await um.GeneratePasswordResetTokenAsync(u);
        TempData["ResetLink"] = Url.Action("Reset", "Password", new { userId = u.Id, token }, Request.Scheme);
        TempData["ResetFor"] = u.FullName;
        db.AuditLogs.Add(new AuditLog { ActorId = um.GetUserId(User), Action = "ResetLinkCreated", Entity = "User", EntityId = u.Id, Details = "valid 1 hour" });
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}