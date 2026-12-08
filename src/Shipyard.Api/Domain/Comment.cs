namespace Shipyard.Api.Domain;

public sealed class Comment : Entity, IHasTimestamps
{
    public long Id { get; set; }

    public long TaskId { get; set; }

    public TaskItem? Task { get; set; }

    public long UserId { get; set; }

    public User? User { get; set; }

    public string Body { get; set; } = "";

    /// <summary>Denormalised counter (Laravel: withCount cached in a column, incremented under a row lock).</summary>
    public long LikesCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CommentLike
{
    public long Id { get; set; }

    public long CommentId { get; set; }

    public long UserId { get; set; }
}

public sealed class Attachment : IHasTimestamps
{
    public long Id { get; set; }

    public long TaskId { get; set; }

    public TaskItem? Task { get; set; }

    public long UserId { get; set; }

    public User? User { get; set; }

    public string Name { get; set; } = "";

    public string Path { get; set; } = "";

    public long Size { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
