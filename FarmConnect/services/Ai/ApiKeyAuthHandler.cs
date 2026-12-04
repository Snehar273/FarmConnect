using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
namespace FarmConnect.Services;

/// <summary>
/// Maps a secret "x-api-key" header to one farmer account, on the server.
/// Keys live in user-secrets or Key Vault. A farmer id is never accepted from the request.
/// </summary>
public class ApiKeyAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    IConfiguration cfg, UserManager<ApplicationUser> users) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "x-api-key";
    const int MinKeyLength = 24;

    static byte[] Hash(string s) => SHA256.HashData(Encoding.UTF8.GetBytes(s ?? ""));

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var given = Request.Headers[HeaderName].ToString();
        if (given.Length == 0) return AuthenticateResult.NoResult();
        var givenHash = Hash(given);

        string email = null;
        foreach (var entry in cfg.GetSection("AiApi:Keys").GetChildren())
        {
            var key = entry["Key"];
            if (key?.Length >= MinKeyLength && CryptographicOperations.FixedTimeEquals(givenHash, Hash(key))) email = entry["FarmerEmail"];
        }
        if (email == null) return AuthenticateResult.Fail("Invalid API key.");

        var user = await users.FindByEmailAsync(email);
        if (user == null || await users.IsLockedOutAsync(user) || !await users.IsInRoleAsync(user, "Farmer"))
            return AuthenticateResult.Fail("This API key is not linked to an active farmer.");

        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Name, user.FullName ?? "Farmer"),
            new Claim(ClaimTypes.Role, "Farmer")
        }, SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}
