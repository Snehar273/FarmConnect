// namespace FarmConnect.Controllers;

// [Authorize(Roles = "Farmer")]
// public class ProfileController(IFarmerService farmers, UserManager<ApplicationUser> um) : Controller
// {
//     public async Task<IActionResult> Edit() => View(await farmers.GetFarmerProfileAsync(um.GetUserId(User)));

//     [HttpPost, ValidateAntiForgeryToken]
//     public async Task<IActionResult> Edit(string farmName, string location)
//     {
//         if ((farmName ?? "").Length > 100 || (location ?? "").Length > 80) { TempData["Error"] = "Farm name or city is too long."; return RedirectToAction(nameof(Edit)); }
//         var p = await farmers.UpdateFarmerProfileAsync(um.GetUserId(User), farmName?.Trim(), location?.Trim());
//         TempData[p == null ? "Error" : "Ok"] = p == null ? "Profile not found." : "Profile saved.";
//         return RedirectToAction(nameof(Edit));
//     }
// }


using System.Text.RegularExpressions;
using Microsoft.AspNetCore.RateLimiting;
namespace FarmConnect.Controllers;

[Authorize]
public class ProfileController(UserManager<ApplicationUser> um, SignInManager<ApplicationUser> sm, ApplicationDbContext db) : Controller
{
    static readonly string[] SecActions = { "ProfileUpdated", "PhoneChanged", "PasswordChanged", "SignedOutEverywhere", "PasswordResetDone" };

    async Task<ProfileVm> LoadAsync(ApplicationUser u)
    {
        var role = (await um.GetRolesAsync(u)).FirstOrDefault() ?? "Buyer";
        var vm = new ProfileVm { FullName = u.FullName, Phone = u.PhoneNumber, Email = u.Email, Role = role, Joined = u.CreatedAt };
        if (role == "Farmer") { var p = await db.FarmerProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == u.Id); vm.FarmName = p?.FarmName; vm.Place = p?.Location; }
        else if (role == "Buyer") { var p = await db.BuyerProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == u.Id); vm.Place = p?.Address; }
        return vm;
    }

    async Task EventsAsync(string uid) =>
        ViewBag.Events = await db.AuditLogs.AsNoTracking().Where(a => a.ActorId == uid && SecActions.Contains(a.Action)).OrderByDescending(a => a.At).Take(8).ToListAsync();

    IActionResult Sec() => RedirectToAction(nameof(Index), "Profile", null, "security");

    public async Task<IActionResult> Index()
    {
        var u = await um.GetUserAsync(User); if (u == null) return Challenge();
        await EventsAsync(u.Id); return View(await LoadAsync(u));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Update(ProfileVm m, string confirmPassword)
    {
        var u = await um.GetUserAsync(User); if (u == null) return Challenge();
        var role = (await um.GetRolesAsync(u)).FirstOrDefault() ?? "Buyer";
        var name = Regex.Replace((m.FullName ?? "").Trim(), @"\s+", " ");
        var phone = new string((m.Phone ?? "").Where(char.IsDigit).ToArray());
        var place = (m.Place ?? "").Trim(); var farm = (m.FarmName ?? "").Trim();

        if (!Regex.IsMatch(name, @"^[\p{L}\p{M} .'\-]{2,100}$")) ModelState.AddModelError("FullName", "Use 2 to 100 letters. Numbers and symbols are not allowed.");
        if (!Regex.IsMatch(phone, @"^[6-9]\d{9}$")) ModelState.AddModelError("Phone", "Enter a 10-digit mobile number starting with 6, 7, 8 or 9.");
        if (farm.Length > 100) ModelState.AddModelError("FarmName", "Farm name is too long.");
        if (role == "Farmer" && (place == "" || place.Length > 80)) ModelState.AddModelError("Place", "Enter your city (up to 80 letters) so buyers can find you.");
        if (role == "Buyer" && (place == "" || place.Length > 200)) ModelState.AddModelError("Place", "Enter your delivery city or address (up to 200 letters).");

        var phoneChanged = phone != (u.PhoneNumber ?? "");
        if (phoneChanged && ModelState.IsValid)   // changing the number others will call needs your password
        {
            if (string.IsNullOrEmpty(confirmPassword)) ModelState.AddModelError("confirmPassword", "Enter your password to change your mobile number.");
            else
            {
                var chk = await sm.CheckPasswordSignInAsync(u, confirmPassword, lockoutOnFailure: true);
                if (chk.IsLockedOut) { await sm.SignOutAsync(); TempData["Error"] = "Too many wrong passwords. Your account is locked for a while."; return RedirectToAction("Login", "Account"); }
                if (!chk.Succeeded) ModelState.AddModelError("confirmPassword", "That password is not correct.");
            }
        }
        if (!ModelState.IsValid) { m.Email = u.Email; m.Role = role; m.Joined = u.CreatedAt; await EventsAsync(u.Id); return View("Index", m); }

        u.FullName = name;
        if (phoneChanged) await um.SetPhoneNumberAsync(u, phone); else await um.UpdateAsync(u);
        if (role == "Farmer")
        {
            var p = await db.FarmerProfiles.FirstOrDefaultAsync(x => x.UserId == u.Id);
            if (p == null) { p = new FarmerProfile { UserId = u.Id }; db.FarmerProfiles.Add(p); }
            p.FarmName = farm == "" ? null : farm; p.Location = place;
        }
        else if (role == "Buyer")
        {
            var p = await db.BuyerProfiles.FirstOrDefaultAsync(x => x.UserId == u.Id);
            if (p == null) { p = new BuyerProfile { UserId = u.Id }; db.BuyerProfiles.Add(p); }
            p.Address = place;
        }
        db.AuditLogs.Add(new AuditLog { ActorId = u.Id, Action = phoneChanged ? "PhoneChanged" : "ProfileUpdated", Entity = "User", EntityId = u.Id, Details = phoneChanged ? "mobile number changed" : "details updated" });
        await db.SaveChangesAsync();
        if (phoneChanged) await sm.RefreshSignInAsync(u);   // the security stamp changed; keep this device signed in
        TempData["Ok"] = "Profile saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
    {
        var u = await um.GetUserAsync(User); if (u == null) return Challenge();
        string Err(string t) { TempData["Error"] = t; return null; }
        if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword)) { Err("Please fill in all the password boxes."); return Sec(); }
        if (newPassword != confirmPassword) { Err("The new passwords do not match."); return Sec(); }
        if (newPassword == currentPassword) { Err("Choose a new password that is different from the old one."); return Sec(); }
        var chk = await sm.CheckPasswordSignInAsync(u, currentPassword, lockoutOnFailure: true);
        if (chk.IsLockedOut) { await sm.SignOutAsync(); TempData["Error"] = "Too many wrong passwords. Your account is locked for a while."; return RedirectToAction("Login", "Account"); }
        if (!chk.Succeeded) { Err("Your current password is not correct."); return Sec(); }
        var r = await um.ChangePasswordAsync(u, currentPassword, newPassword);
        if (!r.Succeeded) { Err(string.Join(" ", r.Errors.Select(e => e.Description))); return Sec(); }
        await sm.RefreshSignInAsync(u);   // this device stays signed in, other devices are signed out within a minute
        db.AuditLogs.Add(new AuditLog { ActorId = u.Id, Action = "PasswordChanged", Entity = "User", EntityId = u.Id });
        db.Notifications.Add(new Notification { UserId = u.Id, Message = "Your password was changed. If this was not you, ask the admin to lock your account.", Link = "/Profile" });
        await db.SaveChangesAsync();
        TempData["Ok"] = "Password changed. Other devices were signed out."; return Sec();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SignOutEverywhere()
    {
        var u = await um.GetUserAsync(User); if (u == null) return Challenge();
        await um.UpdateSecurityStampAsync(u);
        db.AuditLogs.Add(new AuditLog { ActorId = u.Id, Action = "SignedOutEverywhere", Entity = "User", EntityId = u.Id });
        await db.SaveChangesAsync(); await sm.SignOutAsync();
        TempData["Ok"] = "You were signed out on all devices. Please log in again.";
        return RedirectToAction("Login", "Account");
    }
}