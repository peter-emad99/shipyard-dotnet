namespace Shipyard.Api.Domain;

/// <summary>
/// Activity log row with a polymorphic subject (Laravel: morphTo). SubjectType is "project" or "task".
/// </summary>
public sealed class Activity : IHasTimestamps
{
    public const string ProjectSubject = "project";
    public const string TaskSubject = "task";

    public long Id { get; set; }

    public long? UserId { get; set; }

    public User? User { get; set; }

    public string SubjectType { get; set; } = "";

    public long SubjectId { get; set; }

    public string Description { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public static Activity ForProject(long projectId, long? userId, string description) =>
        new() { SubjectType = ProjectSubject, SubjectId = projectId, UserId = userId, Description = description };

    public static Activity ForTask(long taskId, long? userId, string description) =>
        new() { SubjectType = TaskSubject, SubjectId = taskId, UserId = userId, Description = description };
}

public sealed class InboxItem : IHasTimestamps
{
    public long Id { get; set; }

    public long UserId { get; set; }

    public string Title { get; set; } = "";

    public string Body { get; set; } = "";

    public string? Url { get; set; }

    public DateTimeOffset? ReadAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Stored feature flag value (Laravel Pennant's "features" table). Scope "__global" or "User|{id}" or "__everyone".</summary>
public sealed class FeatureValue : IHasTimestamps
{
    public string Name { get; set; } = "";

    public string Scope { get; set; } = "";

    public bool Value { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
