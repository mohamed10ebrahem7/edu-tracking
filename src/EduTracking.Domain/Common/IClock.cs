namespace EduTracking.Domain.Common;

/// <summary>Abstraction over the system clock so time-dependent rules are testable.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
