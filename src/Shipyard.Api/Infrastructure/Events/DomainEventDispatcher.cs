using System.Collections.Concurrent;
using System.Reflection;
using Shipyard.Api.Domain.Events;

namespace Shipyard.Api.Infrastructure.Events;

/// <summary>A listener for one event type (Laravel: a listener class with a handle method).</summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default);
}

/// <summary>
/// Resolves every <see cref="IDomainEventHandler{TEvent}"/> for the event from the current DI scope and runs them in order.
/// A failing listener is logged and doesn't fail the request, because the data is already committed.
/// Slow work belongs in a Hangfire job that the listener enqueues.
/// </summary>
public sealed class DomainEventDispatcher(IServiceProvider services, ILogger<DomainEventDispatcher> logger) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, Func<object, IDomainEvent, CancellationToken, Task>> Invokers = new();

    public async Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
        var invoke = Invokers.GetOrAdd(domainEvent.GetType(), static eventType =>
        {
            var method = typeof(IDomainEventHandler<>).MakeGenericType(eventType).GetMethod("HandleAsync")!;
            return (handler, e, ct) => (Task)method.Invoke(handler, [e, ct])!;
        });

        foreach (var handler in services.GetServices(handlerType))
        {
            if (handler is null)
            {
                continue;
            }

            try
            {
                await invoke(handler, domainEvent, cancellationToken);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                logger.LogError(ex.InnerException, "Listener {Listener} failed for {Event}", handler.GetType().Name, domainEvent.GetType().Name);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Listener {Listener} failed for {Event}", handler.GetType().Name, domainEvent.GetType().Name);
            }
        }
    }
}
