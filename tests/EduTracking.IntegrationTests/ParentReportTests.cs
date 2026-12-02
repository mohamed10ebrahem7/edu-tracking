using System.Net;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class ParentReportTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid sara;
    private Guid teacher;
    private int math;

    public ParentReportTests()
    {
        SetUp().GetAwaiter().GetResult();
    }

    private async Task SetUp()
    {
        math = await Seed.SubjectAsync(web.Data);
        teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra", weeks: 6);
        sara = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Seed.ParentAsync(web.Data, "Mona Ali", sara);
        await Classroom.JoinAsync(web.Data, sara, algebra);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 2);
        var sessions = await Classroom.SessionIdsAsync(web.Data, algebra);

        await Attend(sessions[0], 5, visible: true);
        await Attend(sessions[1], 1, visible: false);
    }

    public void Dispose() => web.Dispose();

    private Task<GroupResult> Attend(long session, byte rating, bool visible) =>
        web.Data.Service<TeacherMeetingService, GroupResult>(s => s.SaveAttendanceAsync(teacher, session,
            [new AttendanceInput { StudentId = sara, Attendance = AttendanceStatus.Present, Rating = rating, VisibleToParent = visible }]));

    [Fact]
    public async Task Hidden_ratings_are_left_out_of_the_parents_averages()
    {
        var forParent = await web.Data.Service<StudentReportService, StudentReportViewModel?>(s => s.GetAsync(sara, forParent: true));
        var forStudent = await web.Data.Service<StudentReportService, StudentReportViewModel?>(s => s.GetAsync(sara));

        Assert.Equal(5.0m, forParent!.Overall.AverageRating);
        Assert.Equal(100m, forParent.Overall.Rate);            // attendance itself is not hidden
        Assert.Equal(3.0m, forStudent!.Overall.AverageRating);
    }

    [Fact]
    public async Task Parent_sees_released_results_only_and_upcoming_exams()
    {
        var released = await Classroom.ExamAsync(web.Data, teacher, math, "Fractions quiz", DateTime.UtcNow.AddDays(-4), total: 20, pass: 10);
        await Classroom.MarkExamAsync(web.Data, released, sara, 15, "B", "Good progress");
        var unreleased = await Classroom.ExamAsync(web.Data, teacher, math, "Algebra test", DateTime.UtcNow.AddDays(-1));
        await Classroom.MarkExamAsync(web.Data, unreleased, sara, 30, release: false);
        await Classroom.ExamAsync(web.Data, teacher, math, "Final exam", DateTime.UtcNow.AddDays(9));

        var browser = await web.SignInAsync("mona.ali");
        var html = await browser.GetStringAsync($"/Parent/Reports?child={sara}");

        Assert.Contains("Fractions quiz", html);
        Assert.Contains("Good progress", html);
        Assert.DoesNotContain("Algebra test", html);
        Assert.Contains("Final exam", html);
        await PageSnapshot.SaveAsync(browser, $"/Parent/Reports?child={sara}", "parent-reports");
    }

    [Fact]
    public async Task Another_childs_report_is_not_found()
    {
        var stranger = await Seed.StudentAsync(web.Data, "Not Mine");
        var browser = await web.SignInAsync("mona.ali");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/Parent/Reports?child={stranger}")).StatusCode);
    }
}
