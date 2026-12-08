using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Infrastructure.Auth;

/// <summary>
/// The signed-in user for this request (Laravel: auth()->user()). Loaded once per scope and tracked by EF,
/// so handlers can change and save it. Jobs have no HTTP user; they call <see cref="ActAs"/> to set the actor
/// that listeners attribute activity to (the reference's support.WithActor).
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor accessor, AppDbContext db)
{
    private User? _user;
    private long? _actorOverride;

    public long? Id
    {
        get
        {
            if (_actorOverride is not null)
            {
                return _actorOverride;
            }

            var claim = accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return long.TryParse(claim, out var id) ? id : null;
        }
    }

    public bool IsAuthenticated => Id is not null;

    public long RequireId() => Id ?? throw new UnauthorizedAccessException();

    public async Task<User> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_user is not null && _user.Id == Id)
        {
            return _user;
        }

        var id = RequireId();
        _user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
            ?? throw new NotFoundException("User not found.");
        return _user;
    }

    public async Task<User?> FindAsync(CancellationToken cancellationToken = default) =>
        IsAuthenticated ? await GetAsync(cancellationToken) : null;

    /// <summary>Attribute subsequent changes in this scope to <paramref name="userId"/> (used by jobs).</summary>
    public void ActAs(long? userId)
    {
        _actorOverride = userId;
        _user = null;
    }

    /// <summary>Name of the actor for broadcasts ("Someone" when unknown).</summary>
    public async Task<string> ActorNameAsync(CancellationToken cancellationToken = default)
    {
        var id = Id;
        if (id is null)
        {
            return "Someone";
        }

        return await db.Users.Where(u => u.Id == id).Select(u => u.Name).FirstOrDefaultAsync(cancellationToken) ?? "Someone";
    }
}
