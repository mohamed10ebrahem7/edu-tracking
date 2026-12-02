using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>Housekeeping for private sessions booked in a teacher's free time.</summary>
internal static class PrivateSessions
{
    /// <summary>
    /// Frees the teacher's time once a private session that has not happened yet ends up with nobody
    /// in it and nobody waiting: its meeting, slot and schedule are removed. The class and its
    /// requests stay, so the student still sees the answer (for example a decline message).
    /// </summary>
    public static async Task ReleaseIfEmptyAsync(this IApplicationDbContext db, int groupId)
    {
        var now = DateTime.UtcNow;
        var empty = await db.ClassGroups.AnyAsync(g => g.Id == groupId
            && g.IsPrivate
            && !g.Members.Any(m => m.Status == MemberStatus.Active)
            && !g.JoinRequests.Any(r => r.Status == BookingRequestStatus.Pending || r.Status == BookingRequestStatus.Invited)
            && g.Sessions.Any()
            && g.Sessions.All(s => s.StartUtc > now && !s.Participants.Any()));

        if (!empty)
        {
            return;
        }

        await db.Sessions.Where(s => s.ClassGroupId == groupId).ExecuteDeleteAsync();
        await db.TeacherSlots.Where(s => s.ClassGroupSchedule!.ClassGroupId == groupId).ExecuteDeleteAsync();
        await db.ClassGroupSchedules.Where(s => s.ClassGroupId == groupId).ExecuteDeleteAsync();
    }
}
