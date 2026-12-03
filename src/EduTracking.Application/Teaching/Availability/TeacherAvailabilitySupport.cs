using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Working hours and time off. Neither creates a meeting: the hours decide where a class
/// may be placed and which free cells the schedule paints, and time off keeps generation
/// off certain dates.
/// </summary>
public sealed class TeacherAvailabilitySupport(IApplicationDbContext db)
{
    internal async Task<WallClock> ClockAsync(Guid teacherId) =>
        new(await db.Teachers.Where(t => t.UserId == teacherId).Select(t => t.User.TimeZoneId).FirstOrDefaultAsync());
}
