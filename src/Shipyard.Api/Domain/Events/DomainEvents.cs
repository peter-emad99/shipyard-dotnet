namespace Shipyard.Api.Domain.Events;

/// <summary>Marker for in-process domain events (Laravel: an event class you dispatch).</summary>
public interface IDomainEvent;

// Lifecycle events raised automatically by AppDbContext from the change tracker
// (Laravel: model "created" / "updated" / "deleted" events that listeners subscribe to).

public sealed record EntityCreated<TEntity>(TEntity Entity) : IDomainEvent
    where TEntity : class;

public sealed record EntityUpdated<TEntity>(TEntity Entity, IReadOnlySet<string> ChangedProperties) : IDomainEvent
    where TEntity : class
{
    public bool Changed(string property) => ChangedProperties.Contains(property);
}

public sealed record EntityDeleted<TEntity>(TEntity Entity) : IDomainEvent
    where TEntity : class;

// Explicit business events.

public sealed record TaskAssigned(long TaskId, long AssigneeId, long? AssignedBy) : IDomainEvent;

public sealed record TaskCompleted(long TaskId, long? CompletedBy) : IDomainEvent;
