using Shipyard.Api.Common;

namespace Shipyard.Api.Infrastructure.Realtime;

// The realtime events, one record each, with the channels they go to (reference: events/events.go).

public sealed record TaskChanged(long ProjectId, long TaskId, string Action, long? ActorId, string Actor, string Summary) : IBroadcastEvent
{
    public IEnumerable<string> Channels => Action == "deleted"
        ? [Realtime.Channels.Project(ProjectId)]
        : [Realtime.Channels.Project(ProjectId), Realtime.Channels.Task(TaskId)];
}

public sealed record TaskDeleted(long TaskId, long? ActorId, string Actor) : IBroadcastEvent
{
    public IEnumerable<string> Channels => [Realtime.Channels.Task(TaskId)];
}

public sealed record CommentPosted(long TaskId, CommentEntry Comment) : IBroadcastEvent
{
    public IEnumerable<string> Channels => [Realtime.Channels.Task(TaskId)];
}

public sealed record CommentDeleted(long TaskId, long CommentId) : IBroadcastEvent
{
    public IEnumerable<string> Channels => [Realtime.Channels.Task(TaskId)];
}

public sealed record CommentLikesChanged(long TaskId) : IBroadcastEvent
{
    public IEnumerable<string> Channels => [Realtime.Channels.Task(TaskId)];
}

public sealed record ProjectChanged(long ProjectId, long? ActorId, string Actor, string Summary) : IBroadcastEvent
{
    public IEnumerable<string> Channels => [Realtime.Channels.Project(ProjectId)];
}

public sealed record ProjectStatsRefreshed(long ProjectId, ProjectStats Stats) : IBroadcastEvent
{
    public IEnumerable<string> Channels => [Realtime.Channels.Project(ProjectId)];
}

public sealed record InboxUpdated(long UserId, int Unread) : IBroadcastEvent
{
    public IEnumerable<string> Channels => [Realtime.Channels.User(UserId)];
}

/// <summary>A comment as shown in the task thread.</summary>
public sealed record CommentEntry(long Id, string Body, long LikesCount, UserSummary User, DateTimeOffset CreatedAt);

public sealed record ProjectStats(int Total, int Done, int Overdue, int Progress, DateTimeOffset ComputedAt);
