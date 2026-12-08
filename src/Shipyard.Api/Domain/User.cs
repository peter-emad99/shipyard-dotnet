using Microsoft.AspNetCore.Identity;

namespace Shipyard.Api.Domain;

/// <summary>
/// The Identity user. <see cref="IdentityUser{TKey}"/> already brings Email, PasswordHash, SecurityStamp, etc.
/// (Laravel: the Authenticatable User model with extra columns).
/// </summary>
public sealed class User : IdentityUser<long>, IHasTimestamps
{
    public string Name { get; set; } = "";

    public string? AvatarPath { get; set; }

    public bool IsAdmin { get; set; }

    /// <summary>SHA-256 hex of the personal API token; the plain token is only shown once.</summary>
    public string? ApiTokenHash { get; set; }

    public UserPreferences Preferences { get; set; } = new();

    public DateTimeOffset? EmailVerifiedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<ProjectMember> Memberships { get; set; } = [];

    public bool IsVerified => EmailVerifiedAt is not null;

    public string? AvatarUrl => string.IsNullOrEmpty(AvatarPath) ? null : "/storage/" + AvatarPath;

    public void MarkEmailVerified(DateTimeOffset now)
    {
        EmailVerifiedAt = now;
        EmailConfirmed = true;
    }
}

/// <summary>Stored as a jsonb column on users (Laravel: a JSON-cast attribute).</summary>
public sealed class UserPreferences
{
    public string Theme { get; set; } = "system";

    public bool Digest { get; set; } = true;

    public bool LearningMode { get; set; } = true;
}
