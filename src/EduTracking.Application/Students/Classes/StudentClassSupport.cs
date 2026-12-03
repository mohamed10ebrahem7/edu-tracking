using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>
/// The student's side of class membership: finding a class and asking to join it. The
/// teacher's side (approve, decline, remove) stays in <see cref="ClassGroupSupport"/>, and
/// auto-approval goes through that same code so places are only ever claimed one way.
/// </summary>
public sealed class StudentClassSupport(IApplicationDbContext db)
{
    public const int MaxMessageLength = 1000;

    // ---------- rules ----------

    /// <summary>Open classes for a grade that have not ended and whose teacher is active.</summary>
    internal IQueryable<ClassGroup> JoinableClasses(GradeLevel grade, DateOnly today) =>
        db.ClassGroups.Where(g => g.GradeLevel == grade
            && !g.IsPrivate
            && g.EndDate >= today
            && g.Teacher.User.IsActive);

    internal record ClassFacts(
        int Id,
        Guid TeacherId,
        string? Title,
        string Subject,
        string Teacher,
        string? TeacherBio,
        GradeLevel GradeLevel,
        ClassKind Kind,
        DateOnly StartDate,
        DateOnly EndDate,
        int MembersCount,
        int MaxStudents,
        bool IsOpenForEnrollment,
        bool IsAcceptingBookings,
        bool AutoApproveBookings,
        int MinBookingNoticeHours,
        bool TeacherActive,
        List<(DateTime StartUtc, DateTime EndUtc)> Meetings);

    internal record JoinCheck(ClassFacts Class, JoinState State, string? BlockedReason);

    /// <summary>
    /// Every rule a request must pass, in one place, so the detail page and the request
    /// itself can never disagree. Null when the class does not exist or is not for this grade.
    /// </summary>
    internal async Task<JoinCheck?> CheckAsync(Guid studentId, GradeLevel grade, int groupId)
    {
        var now = DateTime.UtcNow;

        var row = await db.ClassGroups
            .AsNoTracking()
            .Where(g => g.Id == groupId && (g.IsPrivate
                ? g.Members.Any(m => m.StudentId == studentId) || g.JoinRequests.Any(r => r.StudentId == studentId)
                : g.GradeLevel == grade))
            .Select(g => new
            {
                g.Id,
                g.TeacherId,
                g.Title,
                Subject = IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name,
                Teacher = g.Teacher.User.FullName,
                g.Teacher.Bio,
                g.GradeLevel,
                g.Kind,
                g.StartDate,
                g.EndDate,
                g.MembersCount,
                g.MaxStudents,
                g.IsOpenForEnrollment,
                g.IsPrivate,
                g.Teacher.IsAcceptingBookings,
                g.Teacher.AutoApproveBookings,
                g.Teacher.MinBookingNoticeHours,
                TeacherActive = g.Teacher.User.IsActive,
                Meetings = g.Sessions
                    .Where(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)
                    .OrderBy(s => s.StartUtc)
                    .Select(s => new { s.StartUtc, s.EndUtc })
                    .ToList(),
                IsMember = g.Members.Any(m => m.StudentId == studentId && m.Status == MemberStatus.Active),
                IsPending = g.JoinRequests.Any(r => r.StudentId == studentId && r.Status == BookingRequestStatus.Pending),
                IsInvited = g.JoinRequests.Any(r => r.StudentId == studentId && r.Status == BookingRequestStatus.Invited)
            })
            .FirstOrDefaultAsync();

        if (row is null || !row.TeacherActive)
        {
            return null;
        }

        var facts = new ClassFacts(row.Id, row.TeacherId, row.Title, row.Subject, row.Teacher, row.Bio, row.GradeLevel,
            row.Kind, row.StartDate, row.EndDate, row.MembersCount, row.MaxStudents, row.IsOpenForEnrollment,
            row.IsAcceptingBookings, row.AutoApproveBookings, row.MinBookingNoticeHours, row.TeacherActive,
            [.. row.Meetings.Select(m => (m.StartUtc, m.EndUtc))]);

        var open = row.IsOpenForEnrollment && row.IsAcceptingBookings;
        var full = row.MembersCount >= row.MaxStudents;
        var state = StateOf(row.IsMember, row.IsPending, open, full);
        var cutoff = now.AddHours(row.MinBookingNoticeHours);

        string? reason = state switch
        {
            JoinState.Member => T("You are already in this class."),
            _ when row.IsPrivate => row.IsPending ? T("Your booking is waiting for the teacher to confirm it.")
                : row.IsInvited ? T("You have been invited to this session. Accept or decline it under My Classes.")
                : T("This is a private session; it cannot be joined."),
            JoinState.Pending => T("You have already asked to join. The teacher has not answered yet."),
            JoinState.Closed => T("This class is not taking new students right now."),
            JoinState.Full => T("This class is full."),
            _ when !row.Meetings.Any(m => m.StartUtc >= cutoff) => row.Meetings.Count == 0
                ? T("This class has no meetings left.")
                : T("It is too late to join: the teacher needs {0} hours' notice before a meeting.", row.MinBookingNoticeHours),
            _ => null
        };

        return new JoinCheck(facts, state, reason);
    }

    internal static JoinState StateOf(bool isMember, bool isPending, bool open, bool full) =>
        isMember ? JoinState.Member
        : isPending ? JoinState.Pending
        : !open ? JoinState.Closed
        : full ? JoinState.Full
        : JoinState.CanRequest;

    // ---------- display ----------

    /// <summary>
    /// The weekly pattern as the student experiences it: built from the actual upcoming
    /// meetings in the student's own time zone, which may differ from the teacher's.
    /// </summary>
    internal static IReadOnlyList<string> WeeklyPattern(WallClock clock, IEnumerable<(DateTime StartUtc, DateTime EndUtc)> meetings) =>
        [.. meetings
            .Select(m =>
            {
                var (date, start) = clock.ToLocal(m.StartUtc);
                var (_, end) = clock.ToLocal(m.EndUtc);
                return (date.DayOfWeek, start, end);
            })
            .Distinct()
            .OrderBy(p => ((int)p.DayOfWeek + 6) % 7).ThenBy(p => p.start)
            .Select(p => $"{Ui.DayName(p.DayOfWeek)} {p.start:HH\\:mm} - {p.end:HH\\:mm}")];

    internal static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
