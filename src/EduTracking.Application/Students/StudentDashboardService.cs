using EduTracking.Domain;

namespace EduTracking.Application.Students;

/// <summary>Builds the dashboard from the same services the other student pages use.</summary>
public class StudentDashboardService(
    StudentPortalService portal,
    StudentClassService classes,
    StudentScheduleService schedule,
    StudentReportService reports)
{
    public async Task<StudentDashboardViewModel?> GetAsync(Guid studentId)
    {
        if (await portal.GetHeaderAsync(studentId) is not { } student)
        {
            return null;
        }

        var mine = await classes.GetMyClassesAsync(studentId);
        var week = await schedule.GetWeekAsync(studentId, null);
        var upcoming = await schedule.GetUpcomingAsync(studentId, student.TimeZoneId, 5);
        var report = await reports.GetAsync(studentId);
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
