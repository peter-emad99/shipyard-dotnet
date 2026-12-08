using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Auth;
using Shipyard.Api.Infrastructure.Persistence;
using Shipyard.Api.Infrastructure.Storage;

namespace Shipyard.Api.Features.Identity;

/// <summary>GET/POST/DELETE /api/profile — show, update (multipart, with avatar) and delete the account.</summary>
public static class Profile
{
    public sealed record Response(UserSummary Profile, bool HasApiToken, bool MustVerify, UserPreferences Preferences);

    public sealed record UpdateRequest(string Name, string Email, IFormFile? Avatar);

    public sealed record DeleteRequest(string CurrentPassword);

    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp"];

    public sealed class UpdateValidator : AbstractValidator<UpdateRequest>
    {
        public UpdateValidator(AppDbContext db, CurrentUser current)
        {
            RuleFor(r => r.Name).NotEmpty().MaximumLength(120);
            RuleFor(r => r.Email).NotEmpty().EmailAddress().MaximumLength(255)
                .MustAsync(async (email, ct) =>
                {
                    var me = current.RequireId();
                    var normalized = email.Trim().ToUpperInvariant();
                    return !await db.Users.AnyAsync(u => u.NormalizedEmail == normalized && u.Id != me, ct);
                })
                .WithMessage("The email has already been taken.");
            RuleFor(r => r.Avatar)
                .Must(f => f is null || ImageExtensions.Contains(Path.GetExtension(f.FileName).ToLowerInvariant()))
                .WithMessage("The avatar field must be an image.")
                .Must(f => f is null || f.Length <= 2048 * 1024)
                .WithMessage("The avatar field must not be greater than 2048 kilobytes.");
        }
    }

    public sealed class DeleteValidator : AbstractValidator<DeleteRequest>
    {
        public DeleteValidator(CurrentUser current, UserManager<User> users)
        {
            RuleFor(r => r.CurrentPassword).NotEmpty()
                .MustAsync(async (password, ct) => await users.CheckPasswordAsync(await current.GetAsync(ct), password))
                .WithMessage("The password is incorrect.");
        }
    }

    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/profile", Show).WithName("GetProfile");
        group.MapPost("/profile", Update).Validate<UpdateRequest>().DisableAntiforgery().WithName("UpdateProfile");
        group.MapDelete("/profile", Destroy).Validate<DeleteRequest>().WithName("DeleteAccount");
    }

    public static async Task<Response> Show(CurrentUser current, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        return new Response(UserSummary.From(user), user.ApiTokenHash is not null, !user.IsVerified, user.Preferences);
    }

    public static async Task<Ok<MessageResponse>> Update(
        [FromForm] UpdateRequest request,
        CurrentUser current,
        UserManager<User> users,
        IFileStorage storage,
        EmailVerification.Sender verification,
        CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        var email = request.Email.Trim().ToLowerInvariant();
        var emailChanged = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
        var oldAvatar = user.AvatarPath;

        user.Name = request.Name.Trim();
        if (emailChanged)
        {
            user.Email = email;
            user.UserName = email;
            user.EmailVerifiedAt = null;
            user.EmailConfirmed = false;
        }

        if (request.Avatar is not null)
        {
            var path = $"avatars/{Guid.NewGuid():N}{Path.GetExtension(request.Avatar.FileName).ToLowerInvariant()}";
            await using var stream = request.Avatar.OpenReadStream();
            await storage.PutAsync(StorageDisk.Public, path, stream, request.Avatar.ContentType, ct);
            user.AvatarPath = path;
        }

        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw Invalid.Field("email", result.Errors.First().Description);
        }

        if (request.Avatar is not null && !string.IsNullOrEmpty(oldAvatar))
        {
            await storage.DeleteAsync(StorageDisk.Public, oldAvatar, ct);
        }

        if (emailChanged)
        {
            await verification.SendAsync(user, ct);
            return TypedResults.Ok(new MessageResponse("Profile updated. Please verify your new email address."));
        }

        return TypedResults.Ok(new MessageResponse("Profile updated."));
    }

    public static async Task<NoContent> Destroy([FromBody] DeleteRequest request, CurrentUser current, UserManager<User> users, SignInManager<User> signIn, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        await signIn.SignOutAsync();
        await users.DeleteAsync(user);
        return TypedResults.NoContent();
    }
}

/// <summary>PUT /api/password — change the password; the session continues, other cookies keep working until stamp refresh.</summary>
public static class ChangePassword
{
    public sealed record Request(string CurrentPassword, string Password, string PasswordConfirmation);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator(CurrentUser current, UserManager<User> users)
        {
            RuleFor(r => r.CurrentPassword).NotEmpty()
                .MustAsync(async (password, ct) => await users.CheckPasswordAsync(await current.GetAsync(ct), password))
                .WithMessage("The password is incorrect.");
            RuleFor(r => r.Password).StrongPassword();
            RuleFor(r => r.PasswordConfirmation).Equal(r => r.Password).OverridePropertyName("password")
                .WithMessage("The password field confirmation does not match.");
        }
    }

    public static void Map(RouteGroupBuilder group) =>
        group.MapPut("/password", Handle).Validate<Request>().WithName("ChangePassword");

    public static async Task<Ok<MessageResponse>> Handle(Request request, CurrentUser current, UserManager<User> users, SignInManager<User> signIn, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.Password);
        if (!result.Succeeded)
        {
            throw Invalid.Field("password", result.Errors.First().Description);
        }

        await signIn.RefreshSignInAsync(user);
        return TypedResults.Ok(new MessageResponse("Password updated."));
    }
}

/// <summary>
/// DELETE /api/other-sessions — rotate the security stamp so every other cookie fails its next validation,
/// then re-issue this browser's cookie (Laravel: Auth::logoutOtherDevices).
/// </summary>
public static class LogoutOtherSessions
{
    public sealed record Request(string Password);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator(CurrentUser current, UserManager<User> users)
        {
            RuleFor(r => r.Password).NotEmpty()
                .MustAsync(async (password, ct) => await users.CheckPasswordAsync(await current.GetAsync(ct), password))
                .WithMessage("The password is incorrect.");
        }
    }

    public static void Map(RouteGroupBuilder group) =>
        group.MapDelete("/other-sessions", Handle).Validate<Request>().WithName("LogoutOtherSessions");

    public static async Task<Ok<MessageResponse>> Handle([FromBody] Request request, CurrentUser current, UserManager<User> users, SignInManager<User> signIn, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        await users.UpdateSecurityStampAsync(user);
        await signIn.RefreshSignInAsync(user);
        return TypedResults.Ok(new MessageResponse("Logged out on all other devices."));
    }
}

/// <summary>PATCH /api/preferences — any subset of theme / digest / learning_mode.</summary>
public static class UpdatePreferences
{
    public sealed record Request(Optional<string> Theme, Optional<bool> Digest, Optional<bool> LearningMode);

    private static readonly string[] Themes = ["system", "light", "dark"];

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator() =>
            RuleFor(r => r.Theme.Value).Must(t => Themes.Contains(t)).When(r => r.Theme.HasValue)
                .OverridePropertyName("theme").WithMessage("The selected theme is invalid.");
    }

    public static void Map(RouteGroupBuilder group) =>
        group.MapPatch("/preferences", Handle).Validate<Request>().WithName("UpdatePreferences");

    public static async Task<UserPreferences> Handle(Request request, CurrentUser current, AppDbContext db, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        var prefs = new UserPreferences
        {
            Theme = request.Theme.HasValue ? request.Theme.Value : user.Preferences.Theme,
            Digest = request.Digest.HasValue ? request.Digest.Value : user.Preferences.Digest,
            LearningMode = request.LearningMode.HasValue ? request.LearningMode.Value : user.Preferences.LearningMode,
        };
        user.Preferences = prefs;
        await db.SaveChangesAsync(ct);
        return prefs;
    }
}

/// <summary>POST/DELETE /api/api-token — issue (shown once) or revoke the personal API token.</summary>
public static class ApiTokenEndpoints
{
    public sealed record IssuedToken(string Token, string Message);

    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/api-token", Issue).RequireRateLimiting(RateLimits.ApiToken).WithName("IssueApiToken");
        group.MapDelete("/api-token", Revoke).WithName("RevokeApiToken");
    }

    public static async Task<IssuedToken> Issue(CurrentUser current, AppDbContext db, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        var plain = ApiTokens.IssueFor(user);
        await db.SaveChangesAsync(ct);
        return new IssuedToken(plain, "New API token generated. Copy it now — it won't be shown again.");
    }

    public static async Task<Ok<MessageResponse>> Revoke(CurrentUser current, AppDbContext db, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        user.ApiTokenHash = null;
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new MessageResponse("API token revoked."));
    }
}
