using EduTracking.Domain.Courses;
using EduTracking.Domain.Students;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Infrastructure.Persistence.Repositories;

// Enrollments are auto-included (see CourseConfiguration), so every query loads the whole aggregate.
internal sealed class CourseRepository(EduTrackingDbContext db) : ICourseRepository
{
    public Task<Course?> GetByIdAsync(CourseId id, CancellationToken cancellationToken = default) =>
        db.Courses.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Course>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Courses.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Course>> ListByStudentAsync(
        StudentId studentId, CancellationToken cancellationToken = default) =>
        await db.Courses.AsNoTracking()
            .Where(c => c.Enrollments.Any(e => e.StudentId == studentId))
            .ToListAsync(cancellationToken);

    public Task<bool> CodeExistsAsync(CourseCode code, CancellationToken cancellationToken = default) =>
        db.Courses.AnyAsync(c => c.Code == code, cancellationToken);

    public void Add(Course course) => db.Courses.Add(course);
}
