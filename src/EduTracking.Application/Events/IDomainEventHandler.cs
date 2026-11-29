using EduTracking.Domain.Common;

namespace EduTracking.Application.Events;

/// <summary>Reacts to a domain event after the change that raised it has been saved.</summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken = default);
}

/// <summary>Publishes collected domain events to their handlers. Implemented in Infrastructure.</summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}
