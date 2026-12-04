using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FarmConnect.FarmerAPI.Models;
using Microsoft.IdentityModel.Tokens;
namespace FarmConnect.FarmerAPI.Services;

public class TokenService(JwtSettings jwt)
{
    public (string Token, DateTime ExpiresUtc) Create(ApplicationUser u, string role, string location)
    {
        var claims = new List<Claim>
        {
            new("sub", u.Id), new("email", u.Email ?? ""), new("name", u.FullName ?? ""),
            new("role", role), new("jti", Guid.NewGuid().ToString())
        };
        if (!string.IsNullOrWhiteSpace(location)) claims.Add(new Claim("location", location));
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)), SecurityAlgorithms.HmacSha256);
        var exp = DateTime.UtcNow.AddMinutes(jwt.ExpiryMinutes);
        var token = new JwtSecurityToken(jwt.Issuer, jwt.Audience, claims, expires: exp, signingCredentials: creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), exp);
    }
}
