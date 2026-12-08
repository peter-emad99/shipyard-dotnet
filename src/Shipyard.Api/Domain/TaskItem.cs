using NpgsqlTypes;
using Shipyard.Api.Domain.Events;

namespace Shipyard.Api.Domain;

/// <summary>A task. Named TaskItem because <c>Task</c> is System.Threading.Tasks.Task in C#.</summary>
public sealed class TaskItem : Entity, IHasTimestamps
{
    public long Id { get; set; }

    public long ProjectId { get; set; }

    public Project? Project { get; set; }

    public long CreatorId { get; set; }

    public User? Creator { get; set; }

    public long? AssigneeId { get; set; }

    public User? Assignee { get; set; }

    public string Title { get; set; } = "";

    public string Body { get; set; } = "";

    public TaskItemStatus Status { get; set; } = TaskItemStatus.Todo;

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public DateOnly? DueOn { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Stored generated tsvector (title weighted A, body B) used by full-text search.</summary>
    public NpgsqlTsVector? SearchVector { get; set; }

    public List<ChecklistItem> Checklist { get; set; } = [];

    public List<Comment> Comments { get; set; } = [];

    public List<Attachment> Attachments { get; set; } = [];

    public bool IsDone => Status == TaskItemStatus.Done || CompletedAt is not null;

    public void Complete(DateTimeOffset now, long? completedBy)
    {
        Status = TaskItemStatus.Done;
        CompletedAt = now;
        Raise(new TaskCompleted(Id, completedBy));
    }

    public void Reopen()
    {
        Status = TaskItemStatus.Todo;
        CompletedAt = null;
    }
}

public sealed class ChecklistItem
{
    public long Id { get; set; }

    public long TaskId { get; set; }

    public TaskItem? Task { get; set; }

    public string Title { get; set; } = "";

    public bool Done { get; set; }
}
