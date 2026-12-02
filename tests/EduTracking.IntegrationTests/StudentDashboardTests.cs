using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class StudentDashboardTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    private static string Stat(StudentDashboardViewModel model, string label) => model.Stats.Single(s => s.Label == label).Value;

    [Fact]
    public async Task New_student_sees_empty_figures_and_a_prompt_to_find_a_class()
    {
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");

        var model = await web.Data.Service<StudentDashboardService, StudentDashboardViewModel?>(s => s.GetAsync(student));

        Assert.Equal("Sara", model!.FirstName);
        Assert.Null(model.Next);
        Assert.Equal("0", Stat(model, "My Classes"));
        Assert.Equal("—", Stat(model, "Attendance"));

        var browser = await web.SignInAsync("sara.ali");
        Assert.Contains("You are not in a class yet", await browser.GetStringAsync("/Student"));
    }

    [Fact]
    public async Task Dashboard_brings_together_classes_requests_meetings_and_results()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var science = await Seed.SubjectAsync(web.Data, "Science", "SCI");
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        await web.Data.Db(db => { db.TeacherSubjects.Add(new() { TeacherId = teacher, SubjectId = science }); return db.SaveChangesAsync(); });
        var day = Seed.Tomorrow();
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, title: "Algebra", hour: 10, weeks: 6);
        var physics = await Seed.ClassAsync(web.Data, teacher, science, day, day.DayOfWeek, title: "Physics", hour: 12);
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");

        await Classroom.JoinAsync(web.Data, student, algebra);
        await web.Data.Service<StudentClassService, GroupResult>(s => s.RequestToJoinAsync(student, physics, null, student));
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 2);
        var sessions = await Classroom.SessionIdsAsync(web.Data, algebra);
        await Classroom.MarkAsync(web.Data, sessions[0], student, AttendanceStatus.Present, 5);
        await Classroom.MarkAsync(web.Data, sessions[1], student, AttendanceStatus.Present, 4);
        var quiz = await Classroom.ExamAsync(web.Data, teacher, math, "Fractions quiz", DateTime.UtcNow.AddDays(-3), total: 20, pass: 10);
        await Classroom.MarkExamAsync(web.Data, quiz, student, 18);
        await Classroom.ExamAsync(web.Data, teacher, math, "Final exam", DateTime.UtcNow.AddDays(20));

        var model = await web.Data.Service<StudentDashboardService, StudentDashboardViewModel?>(s => s.GetAsync(student));

        Assert.Equal("1", Stat(model!, "My Classes"));
        Assert.Equal("1", Stat(model!, "Waiting for an answer"));
        Assert.Equal("100%", Stat(model!, "Attendance"));
        Assert.Equal("90.0%", Stat(model!, "Average exam score"));
        Assert.Equal("Algebra", model!.Next!.ClassName);
        Assert.Equal(4, model.Upcoming.Count);
        Assert.Equal("Physics", Assert.Single(model.PendingRequests).ClassName);
        Assert.Equal("Fractions quiz", Assert.Single(model.RecentResults).Title);
        Assert.Equal("Final exam", Assert.Single(model.UpcomingExams).Title);

        var browser = await web.SignInAsync("sara.ali");
        var html = await browser.GetStringAsync("/Student");
        Assert.Contains("Welcome back, Sara", html);
        Assert.Contains("Fractions quiz", html);
        Assert.Contains("Physics", html);
        await PageSnapshot.SaveAsync(browser, "/Student", "student-dashboard");
    }
}
