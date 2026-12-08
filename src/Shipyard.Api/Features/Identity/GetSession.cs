using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure;
using Shipyard.Api.Infrastructure.Auth;
using Shipyard.Api.Infrastructure.FeatureFlags;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Features.Identity;

/// <summary>
/// GET /api/session — what every page needs (reference: Inertia shared props from bootstrap/app.go share()).
/// The Angular app loads it on boot and after sign-in/out; it also refreshes the XSRF cookie.
/// </summary>
public static class GetSession
{
    public sealed record AuthState(UserSummary? User, bool IsAdmin, bool Verified, UserPreferences? Preferences);

    public sealed record Response(
        string Name,
        AuthState Auth,
        IReadOnlyDictionary<string, bool> Features,
        int Unread,
        IReadOnlyList<string> ProjectColors);

    public static void Map(RouteGroupBuilder group) =>
        group.MapGet("/session", Handle).AllowAnonymous().WithName("GetSession").WithSummary("Shared page data: user, flags, unread count");

    public static async Task<Response> Handle(CurrentUser current, AppDbContext db, FeatureStore features, IOptions<AppOptions> app, CancellationToken ct)
    {
        var user = await current.FindAsync(ct);
        var flags = await features.AllForAsync(user is null ? null : FeatureScope.Of(user), ct);
        if (user is null)
        {
            flags[FeatureNames.KanbanBoard] = false;
            flags[FeatureNames.DashboardInsights] = false;
        }

        var unread = user is null ? 0 : await db.InboxItems.CountAsync(i => i.UserId == user.Id && i.ReadAt == null, ct);

        return new Response(
            app.Value.Name,
            new AuthState(user is null ? null : UserSummary.From(user), user?.IsAdmin ?? false, user?.IsVerified ?? false, user?.Preferences),
            flags,
            unread,
            ProjectColors.All);
    }
}
