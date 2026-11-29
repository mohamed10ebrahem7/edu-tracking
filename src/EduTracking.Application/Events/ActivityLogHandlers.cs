using EduTracking.Domain.Courses.Events;
using EduTracking.Domain.Students.Events;
using Microsoft.Extensions.Logging;

namespace EduTracking.Application.Events;

/// <summary>
/// Writes an audit trail of learning activity. A natural place to later add notifications
/// (e.g. e-mail on completion) without touching the domain model.
/// </summary>
internal sealed class ActivityLogHandlers(ILogger<ActivityLogHandlers> logger) :
    IDomainEventHandler<StudentRegistered>,
    IDomainEventHandler<StudentEnrolled>,
    IDomainEventHandler<StudentWithdrawn>,
    IDomainEventHandler<EnrollmentCompleted>
{
    public Task HandleAsync(StudentRegistered e, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Student {StudentId} registered with {Email}", e.StudentId, e.Email);
        return Task.CompletedTask;
    }

    public Task HandleAsync(StudentEnrolled e, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Student {StudentId} enrolled in course {CourseId}", e.StudentId, e.CourseId);
        return Task.CompletedTask;
    }

    public Task HandleAsync(StudentWithdrawn e, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Student {StudentId} withdrew from course {CourseId}", e.StudentId, e.CourseId);
        return Task.CompletedTask;
    }

    public Task HandleAsync(EnrollmentCompleted e, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Student {StudentId} completed course {CourseId} with {Score} ({Letter})",
            e.StudentId, e.CourseId, e.Score, e.Letter);
        return Task.CompletedTask;
    }
}
