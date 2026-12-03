using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminClassQuery(int Id, Guid AdminId, string CurrentUserName) : IQuery<AdminClassDetailViewModel?>;

internal sealed class GetAdminClassQueryHandler(IApplicationDbContext db, AdminLookups shared) : IQueryHandler<GetAdminClassQuery, AdminClassDetailViewModel?>
{
    public async Task<AdminClassDetailViewModel?> Handle(GetAdminClassQuery request, CancellationToken cancellationToken)
    {
        var id = request.Id;
        var adminId = request.AdminId;
        var currentUserName = request.CurrentUserName;

        var g = await db.ClassGroups
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.Id, c.Title, Subject = IsArabic ? c.Subject.NameAr ?? c.Subject.Name : c.Subject.Name, c.TeacherId, Teacher = c.Teacher.User.FullName, c.GradeLevel, c.Kind,
                c.MembersCount, c.MaxStudents, c.IsOpenForEnrollment, c.StartDate, c.EndDate,
                Schedule = c.Schedule.OrderBy(s => s.DayOfWeek).Select(s => new { s.DayOfWeek, s.StartTime, s.EndTime }).ToList(),
                Roster = c.Members.OrderBy(m => m.Status).ThenBy(m => m.Student.User.FullName)
                    .Select(m => new AdminMemberRow(m.StudentId, m.Student.User.FullName, m.Status, m.JoinedAtUtc)).ToList(),
                Requests = c.JoinRequests.Where(r => r.Status == BookingRequestStatus.Pending).OrderBy(r => r.RequestedAtUtc)
                    .Select(r => new
                    {
                        Student = r.Student.User.FullName, r.RequestedAtUtc, r.StudentMessage,
                        SentBy = r.RequestedByUserId == r.StudentId ? null
                            : db.Users.Where(u => u.Id == r.RequestedByUserId).Select(u => u.FullName).FirstOrDefault()
                    }).ToList()
            })
            .FirstOrDefaultAsync();

        if (g is null)
        {
            return null;
        }

        var clock = await shared.AdminClockAsync(adminId);
        var name = g.Title ?? g.Subject;
        var meetings = await shared.MeetingsAsync(db.Sessions.Where(s => s.ClassGroupId == id).OrderBy(s => s.StartUtc), clock);

        return new AdminClassDetailViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            Id = g.Id, Name = name, Subject = g.Subject, TeacherId = g.TeacherId, Teacher = g.Teacher,
            GradeLevel = g.GradeLevel, Kind = g.Kind, Members = g.MembersCount, MaxStudents = g.MaxStudents,
            IsOpenForEnrollment = g.IsOpenForEnrollment, StartDate = g.StartDate, EndDate = g.EndDate,
            Schedule = [.. g.Schedule.Select(s => T("{0} {1:HH:mm} - {2:HH:mm} (teacher's time)", Ui.DayName(s.DayOfWeek), s.StartTime, s.EndTime))],
            Roster = g.Roster,
            PendingRequests = [.. g.Requests.Select(r => new AdminRequestRow(r.Student, r.RequestedAtUtc, r.StudentMessage, r.SentBy))],
            Meetings = meetings
        };
    }
}
