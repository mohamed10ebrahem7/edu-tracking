using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// One meeting of a class: its page, its online link, and calling it off. Every query is
/// scoped to the signed-in teacher, so a teacher can never reach another teacher's meeting.
/// </summary>
public sealed class TeacherMeetingSupport(IApplicationDbContext db)
{
    public const int MaxUrlLength = 500;

    public const int MaxReasonLength = 500;

    public const int MaxCommentLength = 2000;

    public const int MaxTopicsLength = 4000;

    public const int MaxHomeworkLength = 2000;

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
            .Where(p => p.SessionId == sessionId && p.Status == ParticipantStatus.Confirmed)
            .Select(p => new
            {
                Row = new MeetingStudentRow(p.StudentId, p.Student.User.FullName, p.Student.GradeLevel, null),
                p.Attendance,
                p.MinutesAttended,
                p.PerformanceRating,
                p.TeacherComment,
                p.IsVisibleToParent
            })
            .ToListAsync();

        var byStudent = marked.ToDictionary(m => m.Row.StudentId);

        return [.. members
            .Concat(marked.Select(m => m.Row).Where(p => members.All(m => m.StudentId != p.StudentId)))
            .Select(r => byStudent.TryGetValue(r.StudentId, out var m)
                ? r with
                {
                    Attendance = m.Attendance,
                    MinutesAttended = m.MinutesAttended,
                    Rating = m.PerformanceRating,
                    Comment = m.TeacherComment,
                    VisibleToParent = m.IsVisibleToParent
                }
                : r)
            .OrderBy(r => r.Name)];
    }
}
