using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Common;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Infrastructure.Realtime;

/// <summary>
/// The single SignalR hub that replaces Reverb + routes/channels.go. Clients subscribe to named channels
/// ("projects.{id}", "tasks.{id}"); each subscribe call is authorized like a private channel. Every connection
/// joins its own "users.{id}" group automatically. Server pushes arrive as <c>event(channel, name, payload)</c>.
/// </summary>
[Authorize]
public sealed class RealtimeHub(AppDbContext db, PresenceTracker presence) : Hub
{
    public const string Path = "/hubs/realtime";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, Channels.User(UserId));
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        foreach (var projectId in presence.LeaveAll(Context.ConnectionId))
        {
            await BroadcastPresenceAsync(projectId);
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>Join a private channel. Returns false when the user may not listen (reference: channel authorize callbacks).</summary>
    public async Task<bool> Subscribe(string channel)
    {
        if (!await CanListenAsync(channel))
        {
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, channel);
        return true;
    }

    public Task Unsubscribe(string channel) => Groups.RemoveFromGroupAsync(Context.ConnectionId, channel);

    /// <summary>Presence channel "projects.{id}.viewers": returns who's here and tells the others.</summary>
    public async Task<IReadOnlyList<UserSummary>> JoinPresence(long projectId)
    {
        if (!await CanListenAsync(Channels.Project(projectId)))
        {
            return [];
        }

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == UserId);
        presence.Join(projectId, Context.ConnectionId, UserSummary.From(user));
        await Groups.AddToGroupAsync(Context.ConnectionId, Channels.Presence(projectId));
        await BroadcastPresenceAsync(projectId);
        return presence.Members(projectId);
    }

    public async Task LeavePresence(long projectId)
    {
        presence.Leave(projectId, Context.ConnectionId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, Channels.Presence(projectId));
        await BroadcastPresenceAsync(projectId);
    }

    /// <summary>Client-to-client event on a presence channel, e.g. "typing" (Echo: whisper / listenForWhisper).</summary>
    public async Task Whisper(long projectId, string name, object payload)
    {
        if (!presence.IsIn(projectId, Context.ConnectionId))
        {
            return;
        }

        await Clients.OthersInGroup(Channels.Presence(projectId))
            .SendAsync("whisper", Channels.Presence(projectId), name, payload);
    }

    private Task BroadcastPresenceAsync(long projectId) =>
        Clients.Group(Channels.Presence(projectId))
            .SendAsync("presence", Channels.Presence(projectId), presence.Members(projectId));

    private long UserId => long.Parse(Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    private async Task<bool> CanListenAsync(string channel)
    {
        var parts = channel.Split('.');
        if (parts.Length != 2)
        {
            return false;
        }

        var userId = UserId;
        var isAdmin = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.IsAdmin).FirstOrDefaultAsync();

        switch (parts[0])
        {
            case "users":
                return parts[1] == userId.ToString(CultureInfo.InvariantCulture);
            case "projects":
                var projectId = long.TryParse(parts[1], out var id)
                    ? id
                    : await db.Projects.AsNoTracking().Where(p => p.Slug == parts[1]).Select(p => p.Id).FirstOrDefaultAsync();
                return projectId != 0 && (isAdmin || await db.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.UserId == userId));
            case "tasks" when long.TryParse(parts[1], out var taskId):
                var taskProject = await db.Tasks.AsNoTracking().Where(t => t.Id == taskId).Select(t => (long?)t.ProjectId).FirstOrDefaultAsync();
                return taskProject is not null && (isAdmin || await db.ProjectMembers.AnyAsync(m => m.ProjectId == taskProject && m.UserId == userId));
            default:
                return false;
        }
    }
}

public static class Channels
{
    public static string User(long id) => $"users.{id}";

    public static string Project(long id) => $"projects.{id}";

    public static string Task(long id) => $"tasks.{id}";

    public static string Presence(long projectId) => $"projects.{projectId}.viewers";
}

/// <summary>
/// Who is viewing which project, per connection. Kept in memory (one API instance); with several instances
/// you'd move this to Redis alongside the SignalR Redis backplane.
/// </summary>
public sealed class PresenceTracker
{
    private readonly ConcurrentDictionary<long, ConcurrentDictionary<string, UserSummary>> _projects = new();

    public void Join(long projectId, string connectionId, UserSummary user) =>
        _projects.GetOrAdd(projectId, _ => new())[connectionId] = user;

    public void Leave(long projectId, string connectionId)
    {
        if (_projects.TryGetValue(projectId, out var connections))
        {
            connections.TryRemove(connectionId, out _);
        }
    }

    public bool IsIn(long projectId, string connectionId) =>
        _projects.TryGetValue(projectId, out var connections) && connections.ContainsKey(connectionId);

    public IEnumerable<long> LeaveAll(string connectionId)
    {
        foreach (var (projectId, connections) in _projects)
        {
            if (connections.TryRemove(connectionId, out _))
            {
                yield return projectId;
            }
        }
    }

    public IReadOnlyList<UserSummary> Members(long projectId) =>
        _projects.TryGetValue(projectId, out var connections)
            ? connections.Values.DistinctBy(u => u.Id).OrderBy(u => u.Name).ToList()
            : [];
}
