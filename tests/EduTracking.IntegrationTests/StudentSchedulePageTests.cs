using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class StudentSchedulePageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Week_and_history_pages_render()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var day = Seed.Tomorrow();
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, title: "Algebra", hour: 10, weeks: 6);
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 2);
        var sessions = await Classroom.SessionIdsAsync(web.Data, algebra);
        await Classroom.MarkAsync(web.Data, sessions[1], student, AttendanceStatus.Late, 3, "Arrived 10 minutes late");
        await Classroom.ReportAsync(web.Data, sessions[1], "Fractions and decimals", "Worksheet page 4");

        var browser = await web.SignInAsync("sara.ali");

        var week = await browser.GetStringAsync("/Student/Schedule");
        Assert.Contains("My Schedule", week);
        await PageSnapshot.SaveAsync(browser, $"/Student/Schedule?week={day:yyyy-MM-dd}", "student-schedule");

        var history = await browser.GetStringAsync("/Student/History");
        Assert.Contains("Fractions and decimals", history);
        Assert.Contains("Worksheet page 4", history);
        Assert.Contains("Arrived 10 minutes late", history);
        Assert.Contains("Late", history);
        await PageSnapshot.SaveAsync(browser, "/Student/History", "student-history");
    }
}
