using EduTracking.Domain.Common;
using EduTracking.Domain.Students;

namespace EduTracking.Domain.Courses.Events;

public sealed record StudentEnrolled(CourseId CourseId, StudentId StudentId, DateTime OccurredOnUtc) : IDomainEvent;

public sealed record StudentWithdrawn(CourseId CourseId, StudentId StudentId, DateTime OccurredOnUtc) : IDomainEvent;

public sealed record EnrollmentCompleted(
    CourseId CourseId, StudentId StudentId, decimal Score, string Letter, DateTime OccurredOnUtc) : IDomainEvent;
