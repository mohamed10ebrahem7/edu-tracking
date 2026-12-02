using EduTracking.Application.Parents;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class ParentDashboardTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    private static string Stat(ParentHomeViewModel model, string label) => model.Stats.Single(s => s.Label == label).Value;

    [Fact]
    public async Task Dashboard_brings_together_both_childrens_meetings_requests_results_and_absences()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var day = Seed.Tomorrow();
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, title: "Algebra", weeks: 6);
        var geometry = await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, GradeLevel.Grade9, title: "Geometry", hour: 10);
        var review = await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, title: "Review", hour: 12);
        var sara = await Seed.StudentAsync(web.Data, "Sara Ali", GradeLevel.Grade7);
        var omar = await Seed.StudentAsync(web.Data, "Omar Ali", GradeLevel.Grade9);
        var parent = await Seed.ParentAsync(web.Data, "Mona Ali", sara, omar);

        await Classroom.JoinAsync(web.Data, sara, algebra);
        await Classroom.JoinAsync(web.Data, omar, geometry);
        await web.Data.Service<StudentClassService, GroupResult>(s => s.RequestToJoinAsync(sara, review, null, parent));
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 1);   // one Algebra meeting just happened
        var first = (await Classroom.SessionIdsAsync(web.Data, algebra))[0];
        await Classroom.MarkAsync(web.Data, first, sara, AttendanceStatus.Absent);
        var quiz = await Classroom.ExamAsync(web.Data, teacher, math, "Fractions quiz", DateTime.UtcNow.AddDays(-2), total: 20, pass: 10);
        await Classroom.MarkExamAsync(web.Data, quiz, sara, 16);

        var home = await web.Data.Service<ParentPortalService, ParentHomeViewModel?>(s => s.GetHomeAsync(parent));

        Assert.Equal("2", Stat(home!, "Children"));
        Assert.Equal("1", Stat(home!, "Waiting for an answer"));
        Assert.Equal("1", Stat(home!, "Recent absences"));
        Assert.Contains(home!.Upcoming, u => u.Child.StudentId == sara && u.Item.ClassName == "Algebra");
        Assert.Contains(home.Upcoming, u => u.Child.StudentId == omar && u.Item.ClassName == "Geometry");
        Assert.Equal(home.Upcoming.OrderBy(u => u.Item.Date).ThenBy(u => u.Item.Start).Select(u => u.Item.SessionId),
            home.Upcoming.Select(u => u.Item.SessionId));
        Assert.Equal("Review", Assert.Single(home.Pending).Item.ClassName);
        Assert.Equal("Fractions quiz", Assert.Single(home.Results).Item.Title);
        Assert.Equal(sara, Assert.Single(home.Absences).Child.StudentId);

        var browser = await web.SignInAsync("mona.ali");
        var html = await browser.GetStringAsync("/Parent");
        Assert.Contains("Welcome, Mona", html);
        Assert.Contains("Recent absences", html);
        Assert.Contains("Fractions quiz", html);
        await PageSnapshot.SaveAsync(browser, "/Parent", "parent-dashboard");
    }
}
