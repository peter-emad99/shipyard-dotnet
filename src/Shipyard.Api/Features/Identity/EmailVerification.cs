using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure;
using Shipyard.Api.Infrastructure.Auth;
using Shipyard.Api.Infrastructure.Mail;

namespace Shipyard.Api.Features.Identity;

/// <summary>
/// Resend the verification link (POST /api/auth/verify-email) and confirm it
/// (POST /api/auth/verify-email/{id}). The emailed link opens the Angular page /verify-email/{id}/{token},
/// which calls the confirm endpoint (Laravel: the signed verification.verify route).
/// </summary>
public static class EmailVerification
{
    public sealed record ConfirmRequest(string Token);

    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/verify-email", Resend)
            .RequireAuthorization(Policies.Session)
            .RequireRateLimiting(RateLimits.Verification)
            .WithName("ResendVerificationEmail");

        group.MapPost("/verify-email/{id:long}", Confirm)
            .RequireAuthorization(Policies.Session)
            .RequireRateLimiting(RateLimits.Verification)
            .WithName("ConfirmEmail");
    }

    public static async Task<Ok<MessageResponse>> Resend(CurrentUser current, Sender sender, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        if (user.IsVerified)
        {
            return TypedResults.Ok(new MessageResponse("Your email address is already verified."));
        }

        await sender.SendAsync(user, ct);
        return TypedResults.Ok(new MessageResponse("A fresh verification link has been sent to your email address."));
    }

    public static async Task<Ok<MessageResponse>> Confirm(long id, ConfirmRequest request, CurrentUser current, UserManager<User> users, TimeProvider clock, CancellationToken ct)
    {
        var user = await current.GetAsync(ct);
        if (user.Id != id)
        {
            throw new ForbiddenException("That verification link belongs to another account.");
        }

        if (user.IsVerified)
        {
            return TypedResults.Ok(new MessageResponse("Your email address has been verified."));
        }

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch (FormatException)
        {
            throw Invalid.Field("token", "That verification link is invalid or has expired. Request a fresh one below.");
        }

        var result = await users.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
        {
            throw Invalid.Field("token", "That verification link is invalid or has expired. Request a fresh one below.");
        }

        user.MarkEmailVerified(clock.GetUtcNow());
        await users.UpdateAsync(user);
        return TypedResults.Ok(new MessageResponse("Your email address has been verified."));
    }

    /// <summary>Builds and queues the verification email (Laravel: $user->sendEmailVerificationNotification()).</summary>
    public sealed class Sender(UserManager<User> users, IMailer mailer, AppUrls urls)
    {
        public async Task SendAsync(User user, CancellationToken ct)
        {
            var token = await users.GenerateEmailConfirmationTokenAsync(user);
            var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var url = urls.To($"/verify-email/{user.Id}/{encoded}");
            await mailer.QueueAsync(new VerifyEmailMail(user.Name, url) { To = MailRecipient.Of(user) }, ct);
        }
    }
}
