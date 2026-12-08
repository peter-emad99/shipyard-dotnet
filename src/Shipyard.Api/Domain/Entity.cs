using Shipyard.Api.Domain.Events;

namespace Shipyard.Api.Domain;

/// <summary>
/// Base class for aggregates that raise domain events (Laravel: a model that dispatches events).
/// Events are collected here and dispatched by <c>AppDbContext</c> after <c>SaveChangesAsync</c> succeeds.
/// </summary>
public abstract class Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}

/// <summary>Rows with created_at / updated_at columns, stamped automatically on save.</summary>
public interface IHasTimestamps
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}
