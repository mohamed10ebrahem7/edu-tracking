using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetTeacherClassesQuery(Guid TeacherId, string CurrentUserName) : IQuery<TeacherClassesViewModel>;

internal sealed class GetTeacherClassesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetTeacherClassesQuery, TeacherClassesViewModel>
{
    public async Task<TeacherClassesViewModel> Handle(GetTeacherClassesQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var currentUserName = request.CurrentUserName;

        var clock = await db.TeacherClockAsync(teacherId);
        var today = clock.Today();
        var now = DateTime.UtcNow;

        var classes = await db.ClassGroups
            .AsNoTracking()
            .Where(g => g.TeacherId == teacherId && (!g.IsPrivate || g.Sessions.Any()))
            .Select(g => new
            {
                g.Id,
                g.Title,
                Subject = IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name,
                g.GradeLevel,
                g.Kind,
                g.MembersCount,
                g.MaxStudents,
                g.IsOpenForEnrollment,
                g.IsPrivate,
                g.StartDate,
                g.EndDate,
                Pending = g.JoinRequests.Count(r => r.Status == BookingRequestStatus.Pending),
                Next = g.Sessions
                    .Where(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)
                    .OrderBy(s => s.StartUtc)
                    .Select(s => (DateTime?)s.StartUtc)
                    .FirstOrDefault(),
                Left = g.Sessions.Count(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)
            })
            .ToListAsync();

        var rows = classes
            .Select(c => new TeacherClassRow(
                c.Id,
                string.IsNullOrWhiteSpace(c.Title) ? c.Subject : c.Title,
                c.Subject,
                c.GradeLevel,
                c.Kind,
                c.MembersCount,
                c.MaxStudents,
                c.IsOpenForEnrollment,
                c.StartDate,
                c.EndDate,
                c.Pending,
                c.Next is { } next ? Local(next) : null,
                c.Left) { IsPrivate = c.IsPrivate })
            .ToList();

        bool IsCurrent(TeacherClassRow r) => r.EndDate >= today || r.MeetingsLeft > 0;

        var attention = await db.Sessions
            .AsNoTracking()
            .Where(s => s.TeacherId == teacherId
                && s.EndUtc <= now
                && s.Status != SessionStatus.Cancelled
                && s.Status != SessionStatus.CancelledByTeacher
                && (s.Status != SessionStatus.Completed || s.Report == null)
                && (s.Participants.Any() || s.ClassGroup.Members.Any(m => m.JoinedAtUtc <= s.EndUtc
                    && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && s.StartUtc < m.EndedAtUtc)))))
            .OrderByDescending(s => s.StartUtc)
            .Take(TeacherClassesSupport.NeedsAttentionLimit)
            .Select(s => new
            {
                s.Id,
                s.ClassGroupId,
                s.ClassGroup.Title,
                Subject = IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name,
                s.StartUtc,
                Completed = s.Status == SessionStatus.Completed,
                HasReport = s.Report != null
            })
            .ToListAsync();

        var needs = attention
            .Select(a =>
            {
                var (date, start) = clock.ToLocal(a.StartUtc);
                return new NeedsAttentionRow(a.Id, a.ClassGroupId, string.IsNullOrWhiteSpace(a.Title) ? a.Subject : a.Title,
                    date, start, !a.Completed, !a.HasReport);
            })
            .ToList();

        var current = rows.Where(IsCurrent).OrderBy(r => r.NextMeetingLocal ?? DateTime.MaxValue).ToList();
        var students = await db.ClassGroupMembers
            .Where(m => m.ClassGroup.TeacherId == teacherId && m.Status == MemberStatus.Active)
            .Select(m => m.StudentId)
            .Distinct()
            .CountAsync();

        return new TeacherClassesViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            ZoneName = clock.ZoneName,
            Current = current,
            Finished = [.. rows.Where(r => !IsCurrent(r)).OrderByDescending(r => r.EndDate)],
            NeedsAttention = needs,
            Stats =
            [
                new(N("Running classes"), current.Count.ToString(), null, "bi-collection", "purple"),
                new(N("Students"), students.ToString(), null, "bi-people", "green"),
                new(N("Waiting to join"), current.Sum(r => r.PendingRequests).ToString(), null, "bi-hourglass-split", "orange"),
                new(N("Needs attention"), needs.Count.ToString(),
                    needs.Count == 0 ? T("All meetings written up") : T("Past meetings to finish"), "bi-exclamation-circle",
                    needs.Count == 0 ? "blue" : "red")
            ]
        };

        DateTime Local(DateTime utc)
        {
            var (date, time) = clock.ToLocal(utc);
            return date.ToDateTime(time);
        }
    }
}
