using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// One meeting of a class: its page, its online link, and calling it off. Every query is
/// scoped to the signed-in teacher, so a teacher can never reach another teacher's meeting.
/// </summary>
public class TeacherMeetingService(IApplicationDbContext db)
{
    public const int MaxUrlLength = 500;
    public const int MaxReasonLength = 500;

    public async Task<MeetingViewModel?> GetAsync(Guid teacherId, long sessionId, string currentUserName)
    {
        var session = await db.Sessions
            .AsNoTracking()
            .Where(s => s.Id == sessionId && s.TeacherId == teacherId)
            .Select(s => new
            {
                s.Id,
                s.ClassGroupId,
                s.ClassGroup.Title,
                Subject = s.Subject.Name,
                s.ClassGroup.GradeLevel,
                s.Kind,
                s.StartUtc,
                s.EndUtc,
                s.Status,
                s.CancellationReason,
                s.MeetingUrl,
                HasAttendance = s.Participants.Any()
            })
            .FirstOrDefaultAsync();

        if (session is null)
        {
            return null;
        }

        var clock = await db.TeacherClockAsync(teacherId);
        var (date, start) = clock.ToLocal(session.StartUtc);
        var (_, end) = clock.ToLocal(session.EndUtc);
        var now = DateTime.UtcNow;

        return new MeetingViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            SessionId = session.Id,
            GroupId = session.ClassGroupId,
            ClassName = string.IsNullOrWhiteSpace(session.Title) ? session.Subject : session.Title,
            Subject = session.Subject,
            GradeLevel = session.GradeLevel,
            Kind = session.Kind,
            Date = date,
            Start = start,
            End = end,
            ZoneName = clock.ZoneName,
            Status = session.Status,
            CancellationReason = session.CancellationReason,
            MeetingUrl = session.MeetingUrl,
            HasStarted = session.StartUtc <= now,
            HasEnded = session.EndUtc <= now,
            HasAttendance = session.HasAttendance,
            Roster = await RosterAsync(session.Id, session.ClassGroupId, session.StartUtc, session.EndUtc)
        };
    }

    /// <summary>Sets or clears the online link students use to join.</summary>
    public async Task<GroupResult> SetLinkAsync(Guid teacherId, long sessionId, string? url)
    {
        var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.TeacherId == teacherId);
        if (session is null)
        {
            return GroupResult.Fail("That meeting no longer exists.");
        }

        if (session.Status is SessionStatus.Cancelled or SessionStatus.CancelledByTeacher || session.EndUtc <= DateTime.UtcNow)
        {
            return GroupResult.Fail("The link can only be changed before the meeting ends.");
        }

        var link = string.IsNullOrWhiteSpace(url) ? null : url.Trim();
        if (link is not null)
        {
            if (link.Length > MaxUrlLength)
            {
                return GroupResult.Fail($"Keep the link to {MaxUrlLength} characters.");
            }

            if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return GroupResult.Fail("Enter a full web address starting with https://.");
            }
        }

        session.MeetingUrl = link;
        await db.SaveChangesAsync();

        return GroupResult.Ok(session.ClassGroupId, link is null ? "Online link removed." : "Online link saved.");
    }

    /// <summary>
    /// Calls a meeting off. The meeting stays on record as cancelled, so its students see
    /// what happened, and its time stays blocked on the schedule so nothing else lands there.
    /// </summary>
    public async Task<GroupResult> CancelAsync(Guid teacherId, long sessionId, string? reason)
    {
        var text = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (text is null)
        {
            return GroupResult.Fail("Tell your students why the meeting is cancelled.");
        }

        if (text.Length > MaxReasonLength)
        {
            return GroupResult.Fail($"Keep the reason to {MaxReasonLength} characters.");
        }

        var session = await db.Sessions
            .Include(s => s.Slot)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.TeacherId == teacherId);

        if (session is null)
        {
            return GroupResult.Fail("That meeting no longer exists.");
        }

        if (session.Status != SessionStatus.Scheduled)
        {
            return GroupResult.Fail("Only a scheduled meeting can be cancelled.");
        }

        if (session.EndUtc <= DateTime.UtcNow)
        {
            return GroupResult.Fail("This meeting has already happened.");
        }

        if (await db.SessionParticipants.AnyAsync(p => p.SessionId == sessionId))
        {
            return GroupResult.Fail("Attendance has already been taken for this meeting.");
        }

        session.Status = SessionStatus.CancelledByTeacher;
        session.CancellationReason = text;
        session.Slot.Status = SlotStatus.Unavailable;
        session.Slot.Note = "Cancelled";

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return GroupResult.Fail("Someone changed this meeting while the page was open. Reload and try again.");
        }

        return GroupResult.Ok(session.ClassGroupId, "Meeting cancelled. Your students will see it on their schedule.");
    }

    /// <summary>
    /// Members of the class at the time of the meeting (joined before it ended, and still in
    /// the class or left only after it started), plus anyone already marked for it. This is
    /// the same rule the student schedule uses to decide which meetings are theirs.
    /// </summary>
    internal async Task<IReadOnlyList<MeetingStudentRow>> RosterAsync(long sessionId, int groupId, DateTime startUtc, DateTime endUtc)
    {
        var members = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.ClassGroupId == groupId
                && m.JoinedAtUtc <= endUtc
                && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && startUtc < m.EndedAtUtc)))
            .Select(m => new MeetingStudentRow(m.StudentId, m.Student.User.FullName, m.Student.GradeLevel, m.Status))
            .ToListAsync();

        var marked = await db.SessionParticipants
            .AsNoTracking()
            .Where(p => p.SessionId == sessionId)
            .Select(p => new MeetingStudentRow(p.StudentId, p.Student.User.FullName, p.Student.GradeLevel, null))
            .ToListAsync();

        return [.. members
            .Concat(marked.Where(p => members.All(m => m.StudentId != p.StudentId)))
            .OrderBy(r => r.Name)];
    }
}
