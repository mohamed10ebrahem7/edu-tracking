using EduTracking.Domain.Common;
using EduTracking.Domain.Students;

namespace EduTracking.Domain.Courses;

/// <summary>
/// Entity inside the <see cref="Course"/> aggregate: one student's participation in the course.
/// It is only ever changed through its course, which guards the aggregate's invariants.
/// </summary>
public sealed class Enrollment : Entity<EnrollmentId>
{
    public CourseId CourseId { get; private set; }
    public StudentId StudentId { get; private set; }
    public DateTime EnrolledOnUtc { get; private set; }
    public EnrollmentStatus Status { get; private set; }
    public int ProgressPercent { get; private set; }
    public Grade? FinalGrade { get; private set; }
    public DateTime? ClosedOnUtc { get; private set; }

    private Enrollment() { } // EF Core

    internal Enrollment(CourseId courseId, StudentId studentId, DateTime enrolledOnUtc)
        : base(EnrollmentId.New())
    {
        CourseId = courseId;
        StudentId = studentId;
        EnrolledOnUtc = enrolledOnUtc;
        Status = EnrollmentStatus.Active;
    }

    public bool IsActive => Status == EnrollmentStatus.Active;

    internal void RecordProgress(int percent)
    {
        EnsureActive();
        if (percent is < 0 or > 100)
            throw new DomainException("Progress must be between 0 and 100 percent.");
        if (percent < ProgressPercent)
            throw new DomainException("Progress cannot go backwards.");

        ProgressPercent = percent;
    }

    internal void Complete(Grade grade, DateTime nowUtc)
    {
        EnsureActive();
        ProgressPercent = 100;
        FinalGrade = grade;
        Status = EnrollmentStatus.Completed;
        ClosedOnUtc = nowUtc;
    }

    internal void Withdraw(DateTime nowUtc)
    {
        EnsureActive();
        Status = EnrollmentStatus.Withdrawn;
        ClosedOnUtc = nowUtc;
    }

    private void EnsureActive()
    {
        if (!IsActive)
            throw new DomainException($"Enrollment is {Status.ToString().ToLowerInvariant()} and can no longer change.");
    }
}
