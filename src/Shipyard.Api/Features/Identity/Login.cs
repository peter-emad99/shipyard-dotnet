using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Auth;

namespace Shipyard.Api.Features.Identity;

/// <summary>POST /api/auth/login — cookie sign-in with "remember me" and a per email+IP lockout window.</summary>
public static class Login
{
    public sealed record Request(string Email, string Password, bool Remember);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.Email).NotEmpty().EmailAddress();
            RuleFor(r => r.Password).NotEmpty();
        }
    }

    public static void Map(RouteGroupBuilder group) =>
        group.MapPost("/login", Handle).Validate<Request>().AllowAnonymous().WithName("Login");

    public static async Task<Ok<UserSummary>> Handle(
        Request request,
        HttpContext http,
        SignInManager<User> signIn,
        UserManager<User> users,
        LoginThrottle throttle,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var key = $"{email}|{http.Connection.RemoteIpAddress}";

        if (await throttle.RetryAfterSecondsAsync(key, ct) is { } seconds)
        {
            throw Invalid.Field("email", $"Too many login attempts. Please try again in {seconds} seconds.");
        }

        var user = await users.FindByEmailAsync(email);
        var result = user is null
            ? SignInResult.Failed
            : await signIn.PasswordSignInAsync(user, request.Password, request.Remember, lockoutOnFailure: false);

        if (!result.Succeeded || user is null)
        {
            await throttle.HitAsync(key, ct);
            throw Invalid.Field("email", "These credentials do not match our records.");
        }

        await throttle.ClearAsync(key, ct);
        http.User = await signIn.CreateUserPrincipalAsync(user);

        return TypedResults.Ok(UserSummary.From(user));
    }
}

/// <summary>POST /api/auth/logout.</summary>
public static class Logout
{
    public static void Map(RouteGroupBuilder group) =>
        group.MapPost("/logout", Handle).RequireAuthorization(Policies.Session).WithName("Logout");

    public static async Task<NoContent> Handle(HttpContext http, SignInManager<User> signIn)
    {
        await signIn.SignOutAsync();
        http.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
        return TypedResults.NoContent();
    }
}
