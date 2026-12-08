namespace Shipyard.Api.Domain;

public enum ReviewStatus
{
    /// <summary>Waiting for the project's external checks webhook to call back.</summary>
    AwaitingChecks,

    /// <summary>Waiting for reviewer decisions.</summary>
    Pending,
    Approved,
    ChangesRequested,
    ChecksFailed,
    TimedOut,
    Cancelled,
}

/// <summary>
/// One review round for a task. Replaces the reference app's durable "tasks.review" workflow with an explicit,
/// queryable state machine; Hangfire's delayed jobs provide the timeouts.
/// </summary>
public sealed class TaskReview
{
    public long Id { get; set; }

    public long TaskId { get; set; }

    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;

    public int RequiredApprovals { get; set; } = 1;

    /// <summary>Random token in the callback URL for external checks.</summary>
    public string? ChecksToken { get; set; }

    public DateTimeOffset? ChecksDeadline { get; set; }

    public DateTimeOffset? DecisionDeadline { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public string? FinishReason { get; set; }

    public List<TaskReviewApproval> Approvals { get; set; } = [];

    public bool IsOpen => Status is ReviewStatus.AwaitingChecks or ReviewStatus.Pending;
}

public sealed class TaskReviewApproval
{
    public long Id { get; set; }

    public long ReviewId { get; set; }

    public long ReviewerId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
