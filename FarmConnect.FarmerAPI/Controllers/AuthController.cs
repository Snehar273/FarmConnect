using FarmConnect.FarmerAPI.Data;
using FarmConnect.FarmerAPI.Dtos;
using FarmConnect.FarmerAPI.Models;
using FarmConnect.FarmerAPI.Services;
namespace FarmConnect.FarmerAPI.Controllers;

[ApiController, Route("api/auth"), AllowAnonymous]
public class AuthController(UserManager<ApplicationUser> um, FarmerDbContext db, TokenService tokens) : ApiBase
{
    /// <summary>Log in and receive a JWT. The same token is accepted by all three APIs.</summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var u = await um.FindByEmailAsync(dto.Email);
        if (u == null) return Fail(401, "Invalid email or password.");
        if (await um.IsLockedOutAsync(u)) return Fail(429, "Account is temporarily locked. Try again later.");
        if (!await um.CheckPasswordAsync(u, dto.Password))
        {
            await um.AccessFailedAsync(u);
            return Fail(401, "Invalid email or password.");
        }
        await um.ResetAccessFailedCountAsync(u);
        var role = (await um.GetRolesAsync(u)).FirstOrDefault();
        if (role == null) return Fail(403, "This account has no role.");

        string location = null;
        if (role == AppRoles.Farmer)
            location = await db.FarmerProfiles.AsNoTracking().Where(p => p.UserId == u.Id).Select(p => p.Location).FirstOrDefaultAsync();
        else if (role == AppRoles.Buyer)
            location = await db.BuyerProfiles.AsNoTracking().Where(p => p.UserId == u.Id).Select(p => p.Address).FirstOrDefaultAsync();

        var (token, exp) = tokens.Create(u, role, location);
        return Ok(new TokenDto { AccessToken = token, ExpiresAtUtc = exp, UserId = u.Id, FullName = u.FullName, Role = role });
    }

    /// <summary>Self-registration for Farmer or Buyer (Admin cannot be self-registered).</summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        var u = new ApplicationUser { UserName = dto.Email, Email = dto.Email, FullName = dto.FullName.Trim(), PhoneNumber = dto.Mobile };
        var res = await um.CreateAsync(u, dto.Password);
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError(e.Code, e.Description);
            return ValidationProblem(ModelState);
        }
        await um.AddToRoleAsync(u, dto.Role);
        if (dto.Role == AppRoles.Farmer) db.FarmerProfiles.Add(new FarmerProfile { UserId = u.Id, FarmName = dto.FarmName, Location = dto.Location });
        else db.BuyerProfiles.Add(new BuyerProfile { UserId = u.Id, Address = dto.Location });
        await db.SaveChangesAsync();
        return StatusCode(201, new { userId = u.Id, role = dto.Role, message = "Registered. Call POST /api/auth/login to get a token." });
    }
}
