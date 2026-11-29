using EduTracking.Domain.Courses;
using EduTracking.Domain.Students;

namespace EduTracking.Application.Dashboard;

public sealed record DashboardDto(
    int ActiveStudents,
    int OpenCourses,
    int ActiveEnrollments,
    int CompletedEnrollments,
    decimal? AverageScore);

public interface IDashboardService
{
    Task<DashboardDto> GetAsync(CancellationToken cancellationToken = default);
}

internal sealed class DashboardService(IStudentRepository students, ICourseRepository courses) : IDashboardService
{
    public async Task<DashboardDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var allStudents = await students.ListAsync(cancellationToken);
        var allCourses = await courses.ListAsync(cancellationToken);
        var enrollments = allCourses.SelectMany(c => c.Enrollments).ToList();
        var scores = enrollments.Where(e => e.FinalGrade is not null).Select(e => e.FinalGrade!.Score).ToList();

        return new DashboardDto(
            allStudents.Count(s => s.IsActive),
            allCourses.Count(c => !c.IsArchived),
            enrollments.Count(e => e.Status == EnrollmentStatus.Active),
            enrollments.Count(e => e.Status == EnrollmentStatus.Completed),
            scores.Count > 0 ? decimal.Round(scores.Average(), 2) : null);
    }
}
