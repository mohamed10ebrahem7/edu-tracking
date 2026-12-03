using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>Small lookups every teacher screen needs.</summary>
internal static class TeacherContext
{
    /// <summary>Converts times for the teacher's own time zone.</summary>
    public static async Task<WallClock> TeacherClockAsync(this IApplicationDbContext db, Guid teacherId) =>
        new(await db.Teachers.Where(t => t.UserId == teacherId).Select(t => t.User.TimeZoneId).FirstOrDefaultAsync());

    /// <summary>The teacher's subjects, shown under their name in the topbar.</summary>
    public static async Task<string?> TeacherSubjectLineAsync(this IApplicationDbContext db, Guid teacherId)
    {
        var names = await db.TeacherSubjects
            .Where(ts => ts.TeacherId == teacherId)
            .OrderBy(ts => IsArabic ? ts.Subject.NameAr ?? ts.Subject.Name : ts.Subject.Name)
            .Select(ts => IsArabic ? ts.Subject.NameAr ?? ts.Subject.Name : ts.Subject.Name)
            .ToListAsync();

        return names.Count == 0 ? null : string.Join(", ", names);
    }
}
