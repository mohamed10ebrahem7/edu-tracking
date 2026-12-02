using System.Net;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class ParentScheduleTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid sara;
    private Guid omar;
    private Guid teacher;
    private int algebra;
    private List<long> sessions = [];

    public ParentScheduleTests()
    {
        SetUp().GetAwaiter().GetResult();
    }

    private async Task SetUp()
    {
        var math = await Seed.SubjectAsync(web.Data);
        teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra", weeks: 6);
        sara = await Seed.StudentAsync(web.Data, "Sara Ali");
        omar = await Seed.StudentAsync(web.Data, "Omar Ali", GradeLevel.Grade9);
        await Seed.ParentAsync(web.Data, "Mona Ali", sara, omar);
        await Classroom.JoinAsync(web.Data, sara, algebra);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 2);
        sessions = await Classroom.SessionIdsAsync(web.Data, algebra);

        // The teacher shares one comment with parents and keeps the other for the student only.
        await Attend(sessions[0], AttendanceStatus.Present, 5, "Shared with parents", visible: true);
        await Attend(sessions[1], AttendanceStatus.Late, 2, "Just between us", visible: false);
    }

    public void Dispose() => web.Dispose();

    private Task<GroupResult> Attend(long session, AttendanceStatus status, byte rating, string comment, bool visible) =>
        web.Data.Service<TeacherMeetingService, GroupResult>(s => s.SaveAttendanceAsync(teacher, session,
            [new AttendanceInput { StudentId = sara, Attendance = status, Rating = rating, Comment = comment, VisibleToParent = visible }]));

    [Fact]
    public async Task Parents_see_attendance_but_not_feedback_the_teacher_kept_private()
    {
        var forParent = await web.Data.Service<StudentScheduleService, StudentHistoryViewModel?>(s => s.GetHistoryAsync(sara, 1, forParent: true));
        var forStudent = await web.Data.Service<StudentScheduleService, StudentHistoryViewModel?>(s => s.GetHistoryAsync(sara, 1));

        var hidden = forParent!.Entries.Single(e => e.Meeting.SessionId == sessions[1]);
        Assert.Equal("Late", hidden.Meeting.Badge.Label);
        Assert.Null(hidden.TeacherComment);
        Assert.Null(hidden.Rating);
        Assert.Equal("Shared with parents", forParent.Entries.Single(e => e.Meeting.SessionId == sessions[0]).TeacherComment);

        Assert.Equal("Just between us", forStudent!.Entries.Single(e => e.Meeting.SessionId == sessions[1]).TeacherComment);
    }

    [Fact]
    public async Task Parent_pages_show_the_chosen_childs_schedule_and_history()
    {
        var browser = await web.SignInAsync("mona.ali");

        var week = await browser.GetStringAsync($"/Parent/Schedule?child={sara}");
        Assert.Contains("Sara&#x27;s schedule", week);
        Assert.Contains("Algebra", week);
        await PageSnapshot.SaveAsync(browser, $"/Parent/Schedule?child={sara}", "parent-schedule");

        var history = await browser.GetStringAsync($"/Parent/History?child={sara}");
        Assert.Contains("Shared with parents", history);
        Assert.DoesNotContain("Just between us", history);
        await PageSnapshot.SaveAsync(browser, $"/Parent/History?child={sara}", "parent-history");

        // With no child named, the first child (alphabetically) is shown.
        Assert.Contains("Omar&#x27;s schedule", await browser.GetStringAsync("/Parent/Schedule"));
    }

    [Fact]
    public async Task Other_peoples_children_are_not_found()
    {
        var stranger = await Seed.StudentAsync(web.Data, "Not Mine");
        var browser = await web.SignInAsync("mona.ali");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/Parent/Schedule?child={stranger}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/Parent/History?child={stranger}")).StatusCode);
    }

    [Fact]
    public async Task Parent_without_children_gets_a_note_on_child_pages()
    {
        await Seed.ParentAsync(web.Data, "Nada Sami");
        var browser = await web.SignInAsync("nada.sami");

        Assert.Contains("No child is linked to your account yet", await browser.GetStringAsync("/Parent/Schedule"));
    }
}
