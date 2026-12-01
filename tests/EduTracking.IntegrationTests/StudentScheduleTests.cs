using EduTracking.Application.Students;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class StudentScheduleTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private int math;
    private Guid teacher;
    private Guid student;

    public async Task InitializeAsync()
    {
        math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        student = await Seed.StudentAsync(app, "Sara Ali");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<int> NewClass(int weeks = 4, int hour = 16, string? title = "Algebra") =>
        Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, weeks: weeks, title: title, hour: hour);

    private Task<StudentWeekViewModel?> Week(Guid? who = null, DateOnly? week = null) =>
        app.Service<StudentScheduleService, StudentWeekViewModel?>(s => s.GetWeekAsync(who ?? student, week ?? Seed.Tomorrow()));

    private Task<StudentHistoryViewModel?> History(int page = 1) =>
        app.Service<StudentScheduleService, StudentHistoryViewModel?>(s => s.GetHistoryAsync(student, page));

    private static IEnumerable<StudentMeeting> All(StudentWeekViewModel week) => week.Days.SelectMany(d => d.Meetings);

    [Fact]
    public async Task Members_see_their_meetings_on_the_right_day_and_time()
    {
        var groupId = await NewClass();
        await Classroom.JoinAsync(app, student, groupId);

        var week = await Week();

        var meeting = Assert.Single(All(week!));
        Assert.Equal(Seed.Tomorrow(), meeting.Date);
        Assert.Equal("16:00 - 17:00", meeting.TimeLabel);
        Assert.Equal("Algebra", meeting.ClassName);
        Assert.Equal("Upcoming", meeting.Badge.Label);
        Assert.Equal(7, week!.Days.Count);
        Assert.Equal(DayOfWeek.Monday, week.WeekStart.DayOfWeek);

        var next = await Week(week: Seed.Tomorrow().AddDays(7));
        Assert.Equal(Seed.Tomorrow().AddDays(7), Assert.Single(All(next!)).Date);
    }

    [Fact]
    public async Task Times_are_shown_in_the_students_own_time_zone()
    {
        // The class meets at 16:00 Cairo time (UTC+2); a student in London (UTC+0 in winter
        // and UTC+1 in summer) sees it two or one hour earlier.
        var london = await Seed.StudentAsync(app, "Lina Kareem", configure: u => u.TimeZoneId = "Europe/London");
        var groupId = await NewClass();
        await Classroom.JoinAsync(app, london, groupId);

        var meeting = Assert.Single(All((await Week(london))!));

        var expected = TimeZoneInfo.ConvertTime(
            new DateTime(Seed.Tomorrow(), new TimeOnly(16, 0)),
            TimeZoneInfo.FindSystemTimeZoneById(Seed.Zone),
            TimeZoneInfo.FindSystemTimeZoneById("Europe/London"));
        Assert.Equal(TimeOnly.FromDateTime(expected), meeting.Start);
    }

    [Fact]
    public async Task Pending_requests_and_other_classes_do_not_appear()
    {
        var groupId = await NewClass();
        await app.Service<StudentClassService, EduTracking.Application.Teaching.GroupResult>(
            s => s.RequestToJoinAsync(student, groupId, null, student));

        Assert.Empty(All((await Week())!));
    }

    [Fact]
    public async Task Leaving_removes_future_meetings_but_keeps_the_past()
    {
        var groupId = await NewClass(weeks: 6);
        await Classroom.JoinAsync(app, student, groupId);
        await Classroom.ShiftIntoPastAsync(app, groupId, 3);   // three meetings past, three ahead

        await app.Service<StudentClassService, EduTracking.Application.Teaching.GroupResult>(
            s => s.LeaveClassAsync(student, groupId, student));

        Assert.Equal(3, (await History())!.Entries.Count);
        var upcoming = await app.Service<StudentScheduleService, IReadOnlyList<StudentMeeting>>(
            s => s.GetUpcomingAsync(student, Seed.Zone, 10));
        Assert.Empty(upcoming);
    }

    [Fact]
    public async Task Meetings_from_before_the_student_joined_are_not_theirs()
    {
        var groupId = await NewClass(weeks: 6);
        await Classroom.ShiftIntoPastAsync(app, groupId, 3);   // three meetings already happened
        await Classroom.JoinAsync(app, student, groupId);      // joins now

        Assert.Empty((await History())!.Entries);
        var upcoming = await app.Service<StudentScheduleService, IReadOnlyList<StudentMeeting>>(
            s => s.GetUpcomingAsync(student, Seed.Zone, 10));
        Assert.Equal(3, upcoming.Count);
    }

    [Fact]
    public async Task History_shows_attendance_feedback_and_the_session_report()
    {
        var groupId = await NewClass(weeks: 2);
        await Classroom.JoinAsync(app, student, groupId);
        await Classroom.ShiftIntoPastAsync(app, groupId, 4);
        var sessions = await Classroom.SessionIdsAsync(app, groupId);
        await Classroom.MarkAsync(app, sessions[1], student, AttendanceStatus.Present, 4, "Great participation");
        await Classroom.ReportAsync(app, sessions[1], "Linear equations", "Exercises 1-10");
        await Classroom.MarkAsync(app, sessions[0], student, AttendanceStatus.Absent);

        var history = await History();

        Assert.Equal(2, history!.Entries.Count);
        var latest = history.Entries[0];
        Assert.Equal(sessions[1], latest.Meeting.SessionId);
        Assert.Equal("Present", latest.Meeting.Badge.Label);
        Assert.Equal((byte)4, latest.Rating);
        Assert.Equal("Great participation", latest.TeacherComment);
        Assert.Equal("Linear equations", latest.TopicsCovered);
        Assert.Equal("Exercises 1-10", latest.Homework);
        Assert.Equal("Absent", history.Entries[1].Meeting.Badge.Label);
    }

    [Fact]
    public async Task Cancelled_meetings_are_marked()
    {
        var groupId = await NewClass();
        await Classroom.JoinAsync(app, student, groupId);
        await app.Db(async db =>
        {
            var first = await db.Sessions.Where(s => s.ClassGroupId == groupId).OrderBy(s => s.StartUtc).FirstAsync();
            first.Status = SessionStatus.CancelledByTeacher;
            first.CancellationReason = "Teacher is ill";
            return await db.SaveChangesAsync();
        });

        var meeting = Assert.Single(All((await Week())!));

        Assert.True(meeting.IsCancelled);
        Assert.Equal("Cancelled", meeting.Badge.Label);
        Assert.Equal("Teacher is ill", meeting.CancellationReason);
    }

    [Fact]
    public async Task History_pages_newest_first()
    {
        var groupId = await NewClass(weeks: 25);
        await Classroom.JoinAsync(app, student, groupId);
        await Classroom.ShiftIntoPastAsync(app, groupId, 30);

        var first = await History();
        var second = await History(2);

        Assert.Equal(StudentHistoryViewModel.PageSize, first!.Entries.Count);
        Assert.True(first.HasMore);
        Assert.Equal(5, second!.Entries.Count);
        Assert.False(second.HasMore);
        var dates = first.Entries.Concat(second.Entries).Select(e => e.Meeting.Date).ToList();
        Assert.Equal(dates.OrderByDescending(d => d), dates);
        Assert.Equal(25, dates.Distinct().Count());
    }
}
