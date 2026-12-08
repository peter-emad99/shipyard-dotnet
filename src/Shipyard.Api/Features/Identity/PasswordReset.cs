using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure;
using Shipyard.Api.Infrastructure.Auth;
using Shipyard.Api.Infrastructure.Mail;

namespace Shipyard.Api.Features.Identity;

/// <summary>POST /api/auth/forgot-password — always answers the same, so it doesn't reveal which emails exist.</summary>
public static class ForgotPassword
{
    public sealed record Request(string Email);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator() => RuleFor(r => r.Email).NotEmpty().EmailAddress();
    }

    public static void Map(RouteGroupBuilder group) =>
        group.MapPost("/forgot-password", Handle)
            .Validate<Request>()
            .AllowAnonymous()
            .RequireRateLimiting(RateLimits.PasswordReset)
            .WithName("ForgotPassword");

    public static async Task<Ok<MessageResponse>> Handle(Request request, UserManager<User> users, IMailer mailer, AppUrls urls, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await users.FindByEmailAsync(email);
        if (user is not null)
        {
            var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(user)));
            var url = urls.To($"/reset-password/{token}?email={Uri.EscapeDataString(email)}");
            await mailer.QueueAsync(new ResetPasswordMail(user.Name, url) { To = MailRecipient.Of(user) }, ct);
        }

        return TypedResults.Ok(new MessageResponse("If that email has an account, we've sent a password reset link."));
    }
}

/// <summary>
/// GET /api/auth/reset-password/{token}?email= tells the page whether the link still works;
/// POST /api/auth/reset-password sets the new password and signs in.
/// </summary>
public static class ResetPassword
{
    public sealed record CheckResponse(string Email, bool Valid);

    public sealed record Request(string Token, string Email, string Password, string PasswordConfirmation);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.Token).NotEmpty();
            RuleFor(r => r.Email).NotEmpty().EmailAddress();
            RuleFor(r => r.Password).StrongPassword();
            RuleFor(r => r.PasswordConfirmation).Equal(r => r.Password).OverridePropertyName("password")
                .WithMessage("The password field confirmation does not match.");
        }
    }

    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/reset-password/{token}", Check).AllowAnonymous().WithName("CheckResetToken");
        group.MapPost("/reset-password", Handle).Validate<Request>().AllowAnonymous().WithName("ResetPassword");
    }

    public static async Task<CheckResponse> Check(string token, string? email, UserManager<User> users)
    {
        var normalized = (email ?? "").Trim().ToLowerInvariant();
        var user = normalized.Length == 0 ? null : await users.FindByEmailAsync(normalized);
        var decoded = Decode(token);
        var valid = user is not null && decoded is not null &&
                    await users.VerifyUserTokenAsync(user, users.Options.Tokens.PasswordResetTokenProvider, UserManager<User>.ResetPasswordTokenPurpose, decoded);
        return new CheckResponse(normalized, valid);
    }

    public static async Task<Ok<MessageResponse>> Handle(Request request, HttpContext http, UserManager<User> users, SignInManager<User> signIn)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim().ToLowerInvariant());
        var token = Decode(request.Token);
        if (user is null || token is null)
        {
            throw Invalid.Field("email", "This password reset token is invalid.");
        }

        var result = await users.ResetPasswordAsync(user, token, request.Password);
        if (!result.Succeeded)
        {
            throw Invalid.Field("email", result.Errors.Any(e => e.Code == "InvalidToken")
                ? "This password reset token is invalid."
                : result.Errors.First().Description);
        }

        await signIn.SignInAsync(user, isPersistent: false);
        http.User = await signIn.CreateUserPrincipalAsync(user);
        return TypedResults.Ok(new MessageResponse("Your password has been reset."));
    }

    private static string? Decode(string token)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
