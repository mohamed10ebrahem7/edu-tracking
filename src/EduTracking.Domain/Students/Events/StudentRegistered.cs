using EduTracking.Domain.Common;

namespace EduTracking.Domain.Students.Events;

public sealed record StudentRegistered(StudentId StudentId, string Email, DateTime OccurredOnUtc) : IDomainEvent;
