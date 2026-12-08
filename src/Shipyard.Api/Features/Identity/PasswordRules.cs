using FluentValidation;

namespace Shipyard.Api.Features.Identity;

/// <summary>Password rules shared by register / reset / change (reference: rule.Password.Min(8).Letters().Numbers()).</summary>
public static class PasswordRules
{
    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MinimumLength(8)
            .Must(p => p is null || p.Any(char.IsLetter)).WithMessage("The password field must contain at least one letter.")
            .Must(p => p is null || p.Any(char.IsDigit)).WithMessage("The password field must contain at least one number.");
}
