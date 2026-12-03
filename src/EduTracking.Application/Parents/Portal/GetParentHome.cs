using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using EduTracking.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Parents;

public sealed record GetParentHomeQuery(Guid ParentId) : IQuery<ParentHomeViewModel?>;

internal sealed class GetParentHomeQueryHandler(IApplicationDbContext db, StudentScheduleSupport schedule, StudentReportSupport reports, ParentPortalSupport shared, ISender sender) : IQueryHandler<GetParentHomeQuery, ParentHomeViewModel?>
{
    public async Task<ParentHomeViewModel?> Handle(GetParentHomeQuery request, CancellationToken cancellationToken)
    {
        var parentId = request.ParentId;

        if (await shared.GetHeaderAsync(parentId) is not { } header)
        {
            return null;
        }

        var schools = await db.Students
            .Where(s => header.Children.Select(c => c.StudentId).Contains(s.UserId))
            .Select(s => new { s.UserId, s.School })
            .ToDictionaryAsync(s => s.UserId, s => s.School);

        var cards = new List<ChildCard>();
        var upcoming = new List<FamilyItem<StudentMeeting>>();
        var pending = new List<FamilyItem<MyRequestRow>>();
        var results = new List<FamilyItem<ExamResultRow>>();
        var absences = new List<FamilyItem<StudentMeeting>>();
        var meetingsThisWeek = 0;

        foreach (var child in header.Children)
        {
            var mine = await sender.Send(new GetMyClassesQuery(child.StudentId));
            var next = await schedule.GetUpcomingAsync(child.StudentId, child.TimeZoneId, 5);
            var week = await sender.Send(new GetStudentWeekQuery(child.StudentId, null));
            var history = await sender.Send(new GetStudentHistoryQuery(child.StudentId, 1, ForParent: true));
            var (_, released) = await reports.GetSummaryAsync(child.StudentId, child.TimeZoneId, forParent: true);

            cards.Add(new ChildCard(child, schools.GetValueOrDefault(child.StudentId),
                mine?.Current.Count ?? 0, mine?.PendingCount ?? 0, next.FirstOrDefault()));

            upcoming.AddRange(next.Select(m => new FamilyItem<StudentMeeting>(child, m)));
            pending.AddRange((mine?.Requests ?? [])
                .Where(r => r.Status == BookingRequestStatus.Pending)
                .Select(r => new FamilyItem<MyRequestRow>(child, r)));
            results.AddRange(released.Take(5).Select(r => new FamilyItem<ExamResultRow>(child, r)));
            meetingsThisWeek += week?.MeetingCount ?? 0;

            var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-ParentHomeViewModel.AbsenceWindowDays));
            absences.AddRange((history?.Entries ?? [])
                .Select(e => e.Meeting)
                .Where(m => m.Attendance == AttendanceStatus.Absent && m.Date >= since)
                .Select(m => new FamilyItem<StudentMeeting>(child, m)));
        }

        return header.Apply(new ParentHomeViewModel
        {
            Cards = cards,
            Upcoming = [.. upcoming.OrderBy(u => u.Item.Date).ThenBy(u => u.Item.Start).Take(6)],
            Pending = [.. pending.OrderByDescending(p => p.Item.RequestedAtUtc)],
            Results = [.. results.OrderByDescending(r => r.Item.TakenOnLocal).Take(5)],
            Absences = [.. absences.OrderByDescending(a => a.Item.Date)],
            Stats =
            [
                new(N("Children"), header.Children.Count.ToString(), null, "bi-people", "purple"),
                new(N("Classes this week"), meetingsThisWeek.ToString(), null, "bi-calendar-week", "blue"),
                new(N("Waiting for an answer"), pending.Count.ToString(), pending.Count == 0 ? null : T("Join requests"), "bi-hourglass-split", "orange"),
                new(N("Recent absences"), absences.Count.ToString(), T("Last {0} days", ParentHomeViewModel.AbsenceWindowDays),
                    "bi-exclamation-circle", absences.Count == 0 ? "green" : "red")
            ]
        });
    }
}
