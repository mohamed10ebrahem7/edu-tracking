using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class StudentReportPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Reports_page_shows_results_attendance_and_upcoming_exams()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        var day = Seed.Tomorrow();
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, title: "Algebra", weeks: 6);
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");
        await Classroom.JoinAsync(web.Data, student, algebra);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 4);
        var sessions = await Classroom.SessionIdsAsync(web.Data, algebra);
        await Classroom.MarkAsync(web.Data, sessions[0], student, AttendanceStatus.Present, 5);
        await Classroom.MarkAsync(web.Data, sessions[1], student, AttendanceStatus.Late, 4);
        await Classroom.MarkAsync(web.Data, sessions[2], student, AttendanceStatus.Absent);
        var quiz = await Classroom.ExamAsync(web.Data, teacher, math, "Fractions quiz", DateTime.UtcNow.AddDays(-9), total: 20, pass: 10);
        var midterm = await Classroom.ExamAsync(web.Data, teacher, math, "Midterm", DateTime.UtcNow.AddDays(-3));
        await Classroom.MarkExamAsync(web.Data, quiz, student, 17, "A", "Well done");
        await Classroom.MarkExamAsync(web.Data, midterm, student, 45, "D", "Revise chapter 3");
        await Classroom.ExamAsync(web.Data, teacher, math, "Final exam", DateTime.UtcNow.AddDays(20));

        var browser = await web.SignInAsync("sara.ali");
        var html = await browser.GetStringAsync("/Student/Reports");

        Assert.Contains("Fractions quiz", html);
        Assert.Contains("Revise chapter 3", html);
        Assert.Contains("Not passed", html);
        Assert.Contains("Final exam", html);
        Assert.Contains("67%", html);   // present + late out of three marked meetings
        await PageSnapshot.SaveAsync(browser, "/Student/Reports", "student-reports");
    }
}
