using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>
/// Shared lookups for the student portal. Every student query is scoped to the signed-in
/// student's id, which is also their user id.
/// </summary>
public class StudentPortalService(IApplicationDbContext db)
{
    /// <summary>Null when the account has no student profile or has been deactivated.</summary>
    public Task<StudentProfileHeader?> GetHeaderAsync(Guid studentId) =>
        db.Students
            .AsNoTracking()
            .Where(s => s.UserId == studentId && s.User.IsActive)
            .Select(s => new StudentProfileHeader(s.UserId, s.User.FullName, s.GradeLevel, s.User.TimeZoneId))
            .FirstOrDefaultAsync();

    public async Task<StudentHomeViewModel?> GetHomeAsync(Guid studentId) =>
        await GetHeaderAsync(studentId) is { } header ? header.Apply(new StudentHomeViewModel()) : null;
}
