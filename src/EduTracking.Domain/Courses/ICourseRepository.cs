using EduTracking.Domain.Students;

namespace EduTracking.Domain.Courses;

/// <summary>Collection-like access to <see cref="Course"/> aggregates. Implemented in Infrastructure.</summary>
public interface ICourseRepository
{
    /// <summary>Loads the course together with its enrollments (the whole aggregate).</summary>
    Task<Course?> GetByIdAsync(CourseId id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Course>> ListAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Course>> ListByStudentAsync(StudentId studentId, CancellationToken cancellationToken = default);

    Task<bool> CodeExistsAsync(CourseCode code, CancellationToken cancellationToken = default);

    void Add(Course course);
}
