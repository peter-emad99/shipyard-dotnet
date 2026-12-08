using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Auth;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Features.Identity;

/// <summary>POST /api/auth/register — create the account, sign in, send the verification email.</summary>
public static class Register
{
    public sealed record Request(string Name, string Email, string Password, string PasswordConfirmation, bool Terms);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator(AppDbContext db)
        {
            RuleFor(r => r.Name).NotEmpty().MaximumLength(120);
            RuleFor(r => r.Email).NotEmpty().EmailAddress().MaximumLength(255)
                .MustAsync(async (email, ct) =>
                {
                    var normalized = email.Trim().ToUpperInvariant();
                    return !await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct);
                })
                .WithMessage("The email has already been taken.");
            RuleFor(r => r.Password).StrongPassword();
            RuleFor(r => r.PasswordConfirmation).Equal(r => r.Password).OverridePropertyName("password")
                .WithMessage("The password field confirmation does not match.");
            RuleFor(r => r.Terms).Equal(true).WithMessage("The terms field must be accepted.");
        }
    }

    public static void Map(RouteGroupBuilder group) =>
        group.MapPost("/register", Handle)
            .Validate<Request>()
            .AllowAnonymous()
            .RequireRateLimiting(RateLimits.Register)
            .WithName("Register");

    public static async Task<Created<UserSummary>> Handle(
        Request request,
        HttpContext http,
        UserManager<User> users,
        SignInManager<User> signIn,
        EmailVerification.Sender verification,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = new User { Name = request.Name.Trim(), Email = email, UserName = email };

        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            throw new ValidationException(result.Errors.Select(e => new FluentValidation.Results.ValidationFailure(
                e.Code.Contains("Email", StringComparison.Ordinal) || e.Code.Contains("UserName", StringComparison.Ordinal) ? "email" : "password",
                e.Description)));
        }

        await signIn.SignInAsync(user, isPersistent: false);
        http.User = await signIn.CreateUserPrincipalAsync(user);
        await verification.SendAsync(user, ct);

        return TypedResults.Created("/api/session", UserSummary.From(user));
    }
}
