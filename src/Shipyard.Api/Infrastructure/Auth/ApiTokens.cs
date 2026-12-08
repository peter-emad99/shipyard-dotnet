using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Infrastructure.Auth;

/// <summary>Personal API tokens "shp_…", stored as SHA-256 hex (Laravel: Sanctum-style plain-text-once tokens).</summary>
public static class ApiTokens
{
    public const string Scheme = "ApiToken";

    public static string Hash(string plain) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(plain)));

    public static string Generate()
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        return "shp_" + RandomNumberGenerator.GetString(alphabet, 40);
    }

    /// <summary>Issues a new token, replacing any previous one, and returns the plain value.</summary>
    public static string IssueFor(User user)
    {
        var plain = Generate();
        user.ApiTokenHash = Hash(plain);
        return plain;
    }
}

/// <summary>
/// Authenticates "Authorization: Bearer shp_…" requests (Laravel: a custom guard via Auth::viaRequest).
/// An ASP.NET Core authentication handler turns the request into a ClaimsPrincipal, or says "no result".
/// </summary>
public sealed class ApiTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AppDbContext db)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var token = header["Bearer ".Length..].Trim();
        if (token.Length == 0)
        {
            return AuthenticateResult.NoResult();
        }

        var hash = ApiTokens.Hash(token);
        var user = await db.Users.AsNoTracking()
            .Where(u => u.ApiTokenHash == hash)
            .Select(u => new { u.Id, u.Name, u.Email })
            .FirstOrDefaultAsync(Context.RequestAborted);
        if (user is null)
        {
            return AuthenticateResult.Fail("Invalid API token.");
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Email, user.Email ?? ""),
            ],
            Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
