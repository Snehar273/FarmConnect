using Microsoft.AspNetCore.RateLimiting;
namespace FarmConnect.Controllers;

public class PasswordController(UserManager<ApplicationUser> um, ApplicationDbContext db) : Controller
{
    [HttpGet] public IActionResult Forgot() => View(new ForgotVm());

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Forgot(ForgotVm m)
    {
        if (!ModelState.IsValid) return View(m);
        var u = await um.FindByEmailAsync(m.Email.Trim());
        if (u != null && !await um.IsInRoleAsync(u, "Admin"))   // same answer whether or not the account exists
        {
            db.AuditLogs.Add(new AuditLog { ActorId = u.Id, Action = "PasswordResetRequested", Entity = "User", EntityId = u.Id, Details = u.Email });
            foreach (var a in await um.GetUsersInRoleAsync("Admin"))
                db.Notifications.Add(new Notification { UserId = a.Id, Message = $"{u.FullName} asked for a password reset.", Link = "/Reset" });
            await db.SaveChangesAsync();
        }
        return View("ForgotDone");
    }

    [HttpGet]
    public IActionResult Reset(string userId, string token) =>
        string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token) ? NotFound() : View(new ResetVm { UserId = userId, Token = token });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Reset(ResetVm m)
    {
        if (!ModelState.IsValid) return View(m);
        var u = await um.FindByIdAsync(m.UserId);
        const string bad = "This reset link is not valid or has expired. Please ask the admin for a new one.";
        if (u == null) { ModelState.AddModelError("", bad); return View(m); }
        var r = await um.ResetPasswordAsync(u, m.Token, m.Password);
        if (!r.Succeeded)
        {
            foreach (var e in r.Errors) ModelState.AddModelError("", e.Code == "InvalidToken" ? bad : e.Description);
            return View(m);
        }
        db.AuditLogs.Add(new AuditLog { ActorId = u.Id, Action = "PasswordResetDone", Entity = "User", EntityId = u.Id });
        await db.SaveChangesAsync();
        TempData["Ok"] = "Password changed. You can log in now.";
        return RedirectToAction("Login", "Account");
    }
}