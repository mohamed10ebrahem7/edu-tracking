using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class TeacherMeetingTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private Guid teacher;
    private Guid student;
    private int groupId;
    private List<long> sessions = [];

    public async Task InitializeAsync()
    {
        var math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        student = await Seed.StudentAsync(app, "Sara Ali");
        groupId = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        await Classroom.JoinAsync(app, student, groupId);
        sessions = await Classroom.SessionIdsAsync(app, groupId);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<MeetingViewModel?> Meeting(long id, Guid? who = null) =>
        app.Service<TeacherMeetingService, MeetingViewModel?>(s => s.GetAsync(who ?? teacher, id, "T"));

    private Task<GroupResult> Cancel(long id, string? reason = "Teacher is ill", Guid? who = null) =>
        app.Service<TeacherMeetingService, GroupResult>(s => s.CancelAsync(who ?? teacher, id, reason));

    private Task<GroupResult> Link(long id, string? url, Guid? who = null) =>
        app.Service<TeacherMeetingService, GroupResult>(s => s.SetLinkAsync(who ?? teacher, id, url));

    private Task<StudentWeekViewModel?> StudentWeek() =>
        app.Service<StudentScheduleService, StudentWeekViewModel?>(s => s.GetWeekAsync(student, Seed.Tomorrow()));

    [Fact]
    public async Task Meeting_page_lists_the_students_of_the_class()
    {
        var meeting = await Meeting(sessions[0]);

        Assert.Equal("Algebra", meeting!.ClassName);
        Assert.Equal(Seed.Tomorrow(), meeting.Date);
        Assert.Equal("16:00 - 17:00", meeting.TimeLabel);
        Assert.Equal("Sara Ali", Assert.Single(meeting.Roster).Name);
        Assert.Equal("Upcoming", meeting.Badge.Label);
        Assert.True(meeting.CanCancel);
    }

    [Fact]
    public async Task Another_teacher_cannot_open_or_change_the_meeting()
    {
        var other = await Seed.TeacherAsync(app, await Seed.SubjectAsync(app, "Science", "SCI"), "Nour Adel");

        Assert.Null(await Meeting(sessions[0], other));
        Assert.False((await Cancel(sessions[0], who: other)).Succeeded);
        Assert.False((await Link(sessions[0], "https://meet.example.com/x", other)).Succeeded);
        Assert.Equal("Upcoming", (await Meeting(sessions[0]))!.Badge.Label);
    }

    [Fact]
    public async Task Online_link_reaches_the_students_schedule()
    {
        var saved = await Link(sessions[0], "  https://meet.example.com/algebra  ");

        Assert.True(saved.Succeeded, saved.Error);
        var meeting = (await StudentWeek())!.Days.SelectMany(d => d.Meetings).Single();
        Assert.Equal("https://meet.example.com/algebra", meeting.MeetingUrl);

        Assert.True((await Link(sessions[0], "")).Succeeded);
        Assert.Null((await StudentWeek())!.Days.SelectMany(d => d.Meetings).Single().MeetingUrl);
    }

    [Theory]
    [InlineData("meet.example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://files.example.com")]
    public async Task Only_web_links_are_accepted(string url)
    {
        var result = await Link(sessions[0], url);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Cancelling_shows_on_the_students_schedule_and_keeps_the_slot_blocked()
    {
        Assert.Equal("Tell your students why the meeting is cancelled.", (await Cancel(sessions[0], "  ")).Error);

        var cancelled = await Cancel(sessions[0]);

        Assert.True(cancelled.Succeeded, cancelled.Error);
        var meeting = await Meeting(sessions[0]);
        Assert.True(meeting!.IsCancelled);
        Assert.False(meeting.CanCancel);

        var seen = (await StudentWeek())!.Days.SelectMany(d => d.Meetings).Single();
        Assert.True(seen.IsCancelled);
        Assert.Equal("Teacher is ill", seen.CancellationReason);

        var upcoming = await app.Service<StudentScheduleService, IReadOnlyList<StudentMeeting>>(s => s.GetUpcomingAsync(student, Seed.Zone, 10));
        Assert.Equal(3, upcoming.Count);
        Assert.DoesNotContain(upcoming, m => m.SessionId == sessions[0]);

        var week = await app.Service<TeacherScheduleService, ScheduleWeekViewModel>(s => s.GetWeekAsync(teacher, Seed.Tomorrow(), "T"));
        var cell = week.Rows.SelectMany(r => r.Cells).Single(c => c?.SessionId == sessions[0]);
        Assert.Equal(CellKind.Unavailable, cell!.State);

        Assert.False((await Cancel(sessions[0])).Succeeded);
    }

    [Fact]
    public async Task Past_meetings_and_meetings_with_attendance_cannot_be_cancelled()
    {
        await Classroom.MarkAsync(app, sessions[1], student, AttendanceStatus.Present);
        Assert.Equal("Attendance has already been taken for this meeting.", (await Cancel(sessions[1])).Error);

        await Classroom.ShiftIntoPastAsync(app, groupId, 1);
        Assert.Equal("This meeting has already happened.", (await Cancel(sessions[0])).Error);
        Assert.False((await Link(sessions[0], "https://meet.example.com/late")).Succeeded);
    }

    [Fact]
    public async Task Roster_follows_membership_at_the_time_of_the_meeting()
    {
        await Classroom.ShiftIntoPastAsync(app, groupId, 2);   // two meetings past, two ahead
        await app.Service<StudentClassService, GroupResult>(s => s.LeaveClassAsync(student, groupId, student));

        Assert.Equal(MemberStatus.Left, Assert.Single((await Meeting(sessions[0]))!.Roster).Membership);
        Assert.Empty((await Meeting(sessions[3]))!.Roster);
    }
}
