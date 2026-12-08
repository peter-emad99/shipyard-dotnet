using Microsoft.AspNetCore.SignalR;

namespace Shipyard.Api.Infrastructure.Realtime;

/// <summary>An event pushed to SignalR channels (Laravel: a ShouldBroadcast event with broadcastOn()).</summary>
public interface IBroadcastEvent
{
    IEnumerable<string> Channels { get; }
}

public interface IBroadcaster
{
    /// <summary>Push to the event's channels. With <paramref name="toOthers"/> the caller's own socket is skipped
    /// (Laravel: broadcast(...)->toOthers()), identified by the X-Socket-ID header the SPA sends.</summary>
    Task BroadcastAsync(IBroadcastEvent broadcastEvent, bool toOthers = false, CancellationToken cancellationToken = default);
}

public sealed class SignalRBroadcaster(IHubContext<RealtimeHub> hub, IHttpContextAccessor accessor) : IBroadcaster
{
    public const string SocketHeader = "X-Socket-ID";

    public async Task BroadcastAsync(IBroadcastEvent broadcastEvent, bool toOthers = false, CancellationToken cancellationToken = default)
    {
        var name = broadcastEvent.GetType().Name;
        var socket = toOthers ? accessor.HttpContext?.Request.Headers[SocketHeader].ToString() : null;

        foreach (var channel in broadcastEvent.Channels)
        {
            var clients = string.IsNullOrEmpty(socket)
                ? hub.Clients.Group(channel)
                : hub.Clients.GroupExcept(channel, socket);
            await clients.SendAsync("event", channel, name, broadcastEvent, cancellationToken);
        }
    }
}

/// <summary>Records broadcasts for tests (Laravel: Event::fake() for broadcast events).</summary>
public sealed class RecordingBroadcaster : IBroadcaster
{
    private readonly List<(IBroadcastEvent Event, bool ToOthers)> _sent = [];

    public IReadOnlyList<IBroadcastEvent> Sent
    {
        get
        {
            lock (_sent)
            {
                return _sent.Select(s => s.Event).ToList();
            }
        }
    }

    public Task BroadcastAsync(IBroadcastEvent broadcastEvent, bool toOthers = false, CancellationToken cancellationToken = default)
    {
        lock (_sent)
        {
            _sent.Add((broadcastEvent, toOthers));
        }

        return Task.CompletedTask;
    }

    public void Clear()
    {
        lock (_sent)
        {
            _sent.Clear();
        }
    }
}
