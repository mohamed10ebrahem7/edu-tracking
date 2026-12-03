using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetClassGroupDetailQuery(Guid TeacherId, int Id, string CurrentUserName) : IQuery<GroupDetailViewModel?>;

internal sealed class GetClassGroupDetailQueryHandler(IApplicationDbContext db, ClassGroupSupport shared) : IQueryHandler<GetClassGroupDetailQuery, GroupDetailViewModel?>
{
    public async Task<GroupDetailViewModel?> Handle(GetClassGroupDetailQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var id = request.Id;
        var currentUserName = request.CurrentUserName;

        var group = await db.ClassGroups
            .AsNoTracking()
            .Where(g => g.Id == id && g.TeacherId == teacherId)
            .Select(g => new
            {
                g.Id,
                Subject = IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name,
                g.Title,
                g.GradeLevel,
                g.Kind,
                g.MembersCount,
                g.MaxStudents,
                g.StartDate,
                g.EndDate,
                g.RepeatsWeekly,
                g.IsOpenForEnrollment,
                g.IsPrivate,
                Invited = g.JoinRequests.Count(r => r.Status == BookingRequestStatus.Invited),
                Schedule = g.Schedule
                    .OrderBy(s => s.DayOfWeek)
                    .Select(s => $"{Ui.DayName(s.DayOfWeek)} {s.StartTime:HH\\:mm} - {s.EndTime:HH\\:mm}")
                    .ToList(),
                Members = g.Members
                    .OrderBy(m => m.Student.User.FullName)
                    .Select(m => new GroupMemberRow(
                        m.StudentId, m.Student.User.FullName, m.Student.GradeLevel, m.Status, m.JoinedAtUtc))
                    .ToList(),
                Requests = g.JoinRequests
                    .Where(r => r.Status == BookingRequestStatus.Pending)
                    .OrderBy(r => r.RequestedAtUtc)
                    .Select(r => new JoinRequestRow(
                        r.Id, r.Student.User.FullName, r.Student.GradeLevel, r.RequestedAtUtc, r.StudentMessage)
                    {
                        RequestedByName = r.RequestedByUserId == r.StudentId
                            ? null
                            : db.Users.Where(u => u.Id == r.RequestedByUserId).Select(u => u.FullName).FirstOrDefault(),
                        RequestedByParent = db.Parents.Any(p => p.UserId == r.RequestedByUserId)
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (group is null)
        {
            return null;
        }

        var clock = await shared.ClockAsync(teacherId);

        var occurrences = await db.Sessions
            .AsNoTracking()
            .Where(s => s.ClassGroupId == id)
            .OrderBy(s => s.StartUtc)
            .Select(s => new
            {
                s.Id,
                s.SlotId,
                s.StartUtc,
                s.EndUtc,
                s.Slot.Status,
                SessionStatus = s.Status,
                HasAttendance = s.Participants.Any()
            })
            .ToListAsync();

        return new GroupDetailViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await shared.SubjectLineAsync(teacherId),
            Id = group.Id,
            Subject = group.Subject,
            Title = group.Title,
            GradeLevel = group.GradeLevel,
            Kind = group.Kind,
            Members = group.MembersCount,
            MaxStudents = group.MaxStudents,
            StartDate = group.StartDate,
            EndDate = group.EndDate,
            RepeatsWeekly = group.RepeatsWeekly,
            IsOpenForEnrollment = group.IsOpenForEnrollment,
            IsPrivate = group.IsPrivate,
            InvitedCount = group.Invited,
            Schedule = group.Schedule,
            Roster = group.Members,
            PendingRequests = group.Requests,
            Occurrences = [.. occurrences.Select(o =>
            {
                var (date, start) = clock.ToLocal(o.StartUtc);
                var (_, end) = clock.ToLocal(o.EndUtc);
                return new OccurrenceRow(o.SlotId, date, start, end, o.Status, o.HasAttendance)
                {
                    SessionId = o.Id,
                    SessionStatus = o.SessionStatus
                };
            })]
        };
    }
}
