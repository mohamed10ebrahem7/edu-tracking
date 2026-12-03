using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using MediatR;

namespace EduTracking.Application.Students;

public sealed record GetStudentDashboardQuery(Guid StudentId) : IQuery<StudentDashboardViewModel?>;

internal sealed class GetStudentDashboardQueryHandler(StudentScheduleSupport schedule, ISender sender) : IQueryHandler<GetStudentDashboardQuery, StudentDashboardViewModel?>
{
    public async Task<StudentDashboardViewModel?> Handle(GetStudentDashboardQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;

        if (await sender.Send(new GetStudentHeaderQuery(studentId)) is not { } student)
        {
            return null;
        }

        var mine = await sender.Send(new GetMyClassesQuery(studentId));
        var week = await sender.Send(new GetStudentWeekQuery(studentId, null));
        var upcoming = await schedule.GetUpcomingAsync(studentId, student.TimeZoneId, 5);
        var report = await sender.Send(new GetStudentReportQuery(studentId));
        if (mine is null || week is null || report is null)
        {
            return null;
        }

        var pending = mine.Requests.Where(r => r.Status == BookingRequestStatus.Pending).ToList();
        var attendance = report.Stats.Single(s => s.Label == "Attendance");
        var average = report.Stats.Single(s => s.Label == "Average exam score");

        return student.Apply(new StudentDashboardViewModel
        {
            FirstName = student.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? student.FullName,
            ZoneName = week.ZoneName,
            CurrentClasses = mine.Current.Count,
            Invitations = mine.Invitations.Count,
            Upcoming = upcoming,
            PendingRequests = pending,
            RecentResults = [.. report.Results.Take(3)],
            UpcomingExams = [.. report.UpcomingExams.Take(3)],
            Stats =
            [
                new(N("My Classes"), mine.Current.Count.ToString(), null, "bi-collection", "purple"),
                new(N("Meetings this week"), week.MeetingCount.ToString(), null, "bi-calendar-week", "blue"),
                new(N("Waiting for an answer"), pending.Count.ToString(),
                    pending.Count == 0 ? null : T("Join requests"), "bi-hourglass-split", "orange"),
                attendance with { Tone = "green" },
                average
            ]
        });
    }
}
