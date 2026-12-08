using Shipyard.Api.Domain;

namespace Shipyard.Api.Common;

/// <summary>The public shape of a user everywhere in the API (reference: models.UserSummary).</summary>
public sealed record UserSummary(long Id, string Name, string Email, string? AvatarUrl)
{
    public static UserSummary From(User user) => new(user.Id, user.Name, user.Email ?? "", user.AvatarUrl);
}

public sealed record MessageResponse(string Message);
