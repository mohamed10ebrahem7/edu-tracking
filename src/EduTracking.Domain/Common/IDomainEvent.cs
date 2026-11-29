namespace EduTracking.Domain.Common;

/// <summary>Something meaningful that happened in the domain.</summary>
public interface IDomainEvent
{
    DateTime OccurredOnUtc { get; }
}

/// <summary>Implemented by aggregates so infrastructure can collect their events.</summary>
public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
