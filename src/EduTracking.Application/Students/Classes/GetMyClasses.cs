using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using EduTracking.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

public sealed record GetMyClassesQuery(Guid StudentId) : IQuery<MyClassesViewModel?>;

internal sealed class GetMyClassesQueryHandler(IApplicationDbContext db, ISender sender) : IQueryHandler<GetMyClassesQuery, MyClassesViewModel?>
{
    public async Task<MyClassesViewModel?> Handle(GetMyClassesQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;

        if (await sender.Send(new GetStudentHeaderQuery(studentId)) is not { } student)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var now = DateTime.UtcNow;
        var today = clock.Today();

        var memberships = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.StudentId == studentId)
            .Select(m => new
            {
                m.ClassGroupId,
                m.ClassGroup.Title,
                Subject = IsArabic ? m.ClassGroup.Subject.NameAr ?? m.ClassGroup.Subject.Name : m.ClassGroup.Subject.Name,
                Teacher = m.ClassGroup.Teacher.User.FullName,
                m.ClassGroup.Kind,
                m.ClassGroup.EndDate,
                m.JoinedAtUtc,
                m.Status,
                m.EndedAtUtc,
                Meetings = m.ClassGroup.Sessions
                    .Where(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)
                    .OrderBy(s => s.StartUtc)
                    .Select(s => new { s.StartUtc, s.EndUtc })
                    .ToList()
            })
            .ToListAsync();

        var rows = memberships
            .Select(m => new MyClassRow(
                m.ClassGroupId,
                string.IsNullOrWhiteSpace(m.Title) ? m.Subject : m.Title,
                m.Subject,
                m.Teacher,
                m.Kind,
                StudentClassSupport.WeeklyPattern(clock, m.Meetings.Select(x => (x.StartUtc, x.EndUtc))),
                m.Meetings.Count > 0 ? StudentClassSupport.Local(clock, m.Meetings[0].StartUtc) : null,
                m.Meetings.Count,
                m.EndDate,
                m.JoinedAtUtc,
                m.Status,
                m.EndedAtUtc))
            .ToList();

        bool IsCurrent(MyClassRow r) => r.Status == MemberStatus.Active && (r.EndDate >= today || r.MeetingsLeft > 0);

        var invitations = await db.BookingRequests
            .AsNoTracking()
            .Where(r => r.StudentId == studentId && r.Status == BookingRequestStatus.Invited)
            .OrderBy(r => r.RequestedAtUtc)
            .Select(r => new
            {
                r.Id,
                r.ClassGroupId,
                Name = r.ClassGroup.Title ?? (IsArabic ? r.ClassGroup.Subject.NameAr ?? r.ClassGroup.Subject.Name : r.ClassGroup.Subject.Name),
                Teacher = r.Teacher.User.FullName,
                InvitedBy = db.Users.Where(u => u.Id == r.RequestedByUserId).Select(u => u.FullName).FirstOrDefault() ?? "",
                Session = r.ClassGroup.Sessions.OrderBy(s => s.StartUtc).Select(s => new { s.StartUtc, s.EndUtc, s.DefaultPrice }).FirstOrDefault(),
                r.StudentMessage
            })
            .ToListAsync();

        var requests = await db.BookingRequests
            .AsNoTracking()
            .Where(r => r.StudentId == studentId && r.Status != BookingRequestStatus.Invited)
            .OrderByDescending(r => r.RequestedAtUtc)
            .Select(r => new MyRequestRow(
                r.Id,
                r.ClassGroupId,
                r.ClassGroup.Title ?? (IsArabic ? r.ClassGroup.Subject.NameAr ?? r.ClassGroup.Subject.Name : r.ClassGroup.Subject.Name),
                r.Teacher.User.FullName,
                r.RequestedAtUtc,
                r.StudentMessage,
                r.Status,
                r.DecidedAtUtc,
                r.DeclineMessageToStudent)
            {
                RequestedByUserId = r.RequestedByUserId
            })
            .ToListAsync();

        return student.Apply(new MyClassesViewModel
        {
            ZoneName = clock.ZoneName,
            Current = [.. rows.Where(IsCurrent).OrderBy(r => r.NextMeetingLocal ?? DateTime.MaxValue)],
            Past = [.. rows.Where(r => !IsCurrent(r)).OrderByDescending(r => r.EndedAtUtc ?? r.EndDate.ToDateTime(TimeOnly.MinValue))],
            Requests = requests,
            Invitations = [.. invitations
                .Where(i => i.Session is not null && i.Session.StartUtc > now)
                .Select(i => new InvitationRow(i.Id, i.ClassGroupId, i.Name, i.Teacher, i.InvitedBy,
                    StudentClassSupport.Local(clock, i.Session!.StartUtc), (int)(i.Session.EndUtc - i.Session.StartUtc).TotalMinutes,
                    i.Session.DefaultPrice, i.StudentMessage))]
        });
    }
}
