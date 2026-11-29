namespace EduTracking.Domain.Common;

/// <summary>Thrown when an operation would violate a business rule (an invariant).</summary>
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
