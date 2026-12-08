using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Shipyard.Api.Domain;
using Shipyard.Api.Domain.Events;
using Shipyard.Api.Infrastructure.Events;

namespace Shipyard.Api.Infrastructure.Persistence;

/// <summary>
/// The EF Core unit of work. Handlers use it directly (no repositories), the same way Laravel code uses Eloquent.
/// <see cref="IdentityUserContext{TUser,TKey}"/> adds the Identity tables we need (users, claims, logins, tokens)
/// without roles, because admin is a simple flag.
/// </summary>
public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    TimeProvider clock,
    IDomainEventDispatcher dispatcher)
    : IdentityUserContext<User, long>(options), IDataProtectionKeyContext
{
    private int _suppressEvents;

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();

    public DbSet<ProjectSnapshot> ProjectSnapshots => Set<ProjectSnapshot>();

    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    public DbSet<ChecklistItem> ChecklistItems => Set<ChecklistItem>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<CommentLike> CommentLikes => Set<CommentLike>();

    public DbSet<Attachment> Attachments => Set<Attachment>();

    public DbSet<Activity> Activities => Set<Activity>();

    public DbSet<InboxItem> InboxItems => Set<InboxItem>();

    public DbSet<FeatureValue> FeatureValues => Set<FeatureValue>();

    public DbSet<TaskReview> TaskReviews => Set<TaskReview>();

    public DbSet<TaskReviewApproval> TaskReviewApprovals => Set<TaskReviewApproval>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>Saves without raising lifecycle events (Laravel: Model::withoutEvents / seeder WithoutEvents).</summary>
    public IDisposable SuppressEvents()
    {
        _suppressEvents++;
        return new Restore(() => _suppressEvents--);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampTimestamps();

        var pending = _suppressEvents > 0 ? [] : CollectEvents();
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        // Build the events after the save so generated keys (new IDs) are populated.
        foreach (var factory in pending)
        {
            await dispatcher.DispatchAsync(factory(), cancellationToken);
        }

        return result;
    }

    private void StampTimestamps()
    {
        var now = clock.GetUtcNow();
        foreach (var entry in ChangeTracker.Entries<IHasTimestamps>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAt == default)
                {
                    entry.Entity.CreatedAt = now;
                }

                if (entry.Entity.UpdatedAt == default)
                {
                    entry.Entity.UpdatedAt = now;
                }
            }
            else if (entry.State == EntityState.Modified && !entry.Property(nameof(IHasTimestamps.UpdatedAt)).IsModified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }

    /// <summary>
    /// Turns tracked changes on the entities we publish events for into event factories
    /// (Laravel: Eloquent firing created/updated/deleted model events).
    /// </summary>
    private List<Func<IDomainEvent>> CollectEvents()
    {
        var factories = new List<Func<IDomainEvent>>();

        foreach (var entry in ChangeTracker.Entries().ToList())
        {
            switch (entry.Entity)
            {
                case TaskItem task:
                    AddLifecycle(factories, entry, task);
                    break;
                case Project project:
                    AddLifecycle(factories, entry, project);
                    break;
                case Comment comment:
                    AddLifecycle(factories, entry, comment);
                    break;
                case User user when entry.State == EntityState.Added:
                    factories.Add(() => new EntityCreated<User>(user));
                    break;
            }

            if (entry.Entity is Entity aggregate && aggregate.DomainEvents.Count > 0)
            {
                var raised = aggregate.DomainEvents.ToList();
                aggregate.ClearDomainEvents();
                factories.AddRange(raised.Select(e => (Func<IDomainEvent>)(() => FixUp(e, aggregate))));
            }
        }

        return factories;
    }

    private static void AddLifecycle<T>(List<Func<IDomainEvent>> factories, EntityEntry entry, T entity)
        where T : class
    {
        switch (entry.State)
        {
            case EntityState.Added:
                factories.Add(() => new EntityCreated<T>(entity));
                break;
            case EntityState.Modified:
                var changed = entry.Properties
                    .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
                    .Select(p => p.Metadata.Name)
                    .Where(n => n != nameof(IHasTimestamps.UpdatedAt))
                    .ToHashSet();
                if (changed.Count > 0)
                {
                    factories.Add(() => new EntityUpdated<T>(entity, changed));
                }

                break;
            case EntityState.Deleted:
                factories.Add(() => new EntityDeleted<T>(entity));
                break;
        }
    }

    /// <summary>Events raised before the first save carry Id 0; patch them with the generated key.</summary>
    private static IDomainEvent FixUp(IDomainEvent domainEvent, Entity aggregate) => (domainEvent, aggregate) switch
    {
        (TaskCompleted e, TaskItem t) when e.TaskId == 0 => e with { TaskId = t.Id },
        (TaskAssigned e, TaskItem t) when e.TaskId == 0 => e with { TaskId = t.Id },
        _ => domainEvent,
    };

    private sealed class Restore(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
