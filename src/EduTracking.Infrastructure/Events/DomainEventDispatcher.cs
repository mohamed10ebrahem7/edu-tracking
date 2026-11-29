using System.Collections.Concurrent;
using System.Reflection;
using EduTracking.Application.Events;
using EduTracking.Domain.Common;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.Infrastructure.Events;

/// <summary>Resolves every registered <see cref="IDomainEventHandler{TEvent}"/> for each event and invokes it.</summary>
internal sealed class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, MethodInfo> HandleMethods = new();

    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
            var handle = HandleMethods.GetOrAdd(handlerType,
                t => t.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!);

            foreach (var handler in serviceProvider.GetServices(handlerType))
                await (Task)handle.Invoke(handler, [domainEvent, cancellationToken])!;
        }
    }
}
