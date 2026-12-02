using System.Net;
using EduTracking.Application.Admin;
using EduTracking.Application.Students;
using EduTracking.Domain;
using EduTracking.Domain.Identity;

namespace EduTracking.IntegrationTests;

public sealed class AdminExamsTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid admin;
    private Guid omar;
    private Guid nour;
    private Guid sara;
    private Guid ali;
    private int midterm;
    private int quiz;

    public AdminExamsTests()
    {
        SetUp().GetAwaiter().GetResult();
    }

    private async Task SetUp()
    {
        admin = await Seed.UserAsync(web.Data, "Hala Admin", AppRoles.Admin);
        var math = await Seed.SubjectAsync(web.Data);
        var science = await Seed.SubjectAsync(web.Data, "Science", "SCI");
        omar = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        nour = await Seed.TeacherAsync(web.Data, science, "Nour Adel");
        sara = await Seed.StudentAsync(web.Data, "Sara Ali");
        ali = await Seed.StudentAsync(web.Data, "Ali Omar");
        var algebra = await Seed.ClassAsync(web.Data, omar, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        await Classroom.JoinAsync(web.Data, sara, algebra);
        await Classroom.JoinAsync(web.Data, ali, algebra);

        midterm = await Classroom.ExamAsync(web.Data, omar, math, "Midterm", DateTime.UtcNow.AddDays(-5), total: 40, pass: 20);
        await Classroom.MarkExamAsync(web.Data, midterm, sara, 36);
        await Classroom.MarkExamAsync(web.Data, midterm, ali, 14);
        quiz = await Classroom.ExamAsync(web.Data, omar, math, "Quiz", DateTime.UtcNow.AddDays(-1), total: 10, pass: 5);
        await Classroom.MarkExamAsync(web.Data, quiz, sara, 8, release: false);
        await Classroom.ExamAsync(web.Data, nour, science, "Forces test", DateTime.UtcNow.AddDays(7));
        await Classroom.ExamAsync(web.Data, nour, science, "Draft test", DateTime.UtcNow.AddDays(9), published: false);
    }

    public void Dispose() => web.Dispose();

    private Task<AdminExamsViewModel> List(ExamFilter filter) =>
        web.Data.Service<AdminExamService, AdminExamsViewModel>(s => s.ListAsync(admin, filter, "admin"));

    [Fact]
    public async Task Lists_every_teachers_exams_with_status_filters()
    {
        Assert.Equal(4, (await List(new())).Exams.Count);
        Assert.Equal("Forces test", Assert.Single((await List(new() { Status = ExamFilter.Upcoming })).Exams).Title);
        Assert.Equal("Draft test", Assert.Single((await List(new() { Status = ExamFilter.Draft })).Exams).Title);
        Assert.Equal("Quiz", Assert.Single((await List(new() { Status = ExamFilter.AwaitingRelease })).Exams).Title);
        Assert.Equal("Midterm", Assert.Single((await List(new() { Status = ExamFilter.Released })).Exams).Title);
        Assert.Equal(2, (await List(new() { TeacherId = nour })).Exams.Count);
    }

    [Fact]
    public async Task Statistics_are_computed_from_the_marks()
    {
        var row = (await List(new() { Status = ExamFilter.Released })).Exams.Single();

        Assert.Equal(2, row.Statistics.Marked);
        Assert.Equal(2, row.Expected);
        Assert.Equal(62.5m, row.Statistics.AveragePercent);   // (36 + 14) / 2 / 40
        Assert.Equal(50m, row.Statistics.PassRate);
        Assert.Equal((36m, 14m), (row.Statistics.Highest!.Value, row.Statistics.Lowest!.Value));
        Assert.Equal("Results out", row.Badge.Label);

        var all = await List(new());
        Assert.Equal("50%", all.Stats.Single(s => s.Label == "Pass rate").Value);
        Assert.Equal("1", all.Stats.Single(s => s.Label == "Marks not released").Value);
    }

    [Fact]
    public async Task Admin_sees_unreleased_marks_that_students_still_cannot()
    {
        var detail = await web.Data.Service<AdminExamService, AdminExamDetailViewModel?>(s => s.GetAsync(admin, quiz, "admin"));

        Assert.Equal(8m, Assert.Single(detail!.Results).Score);
        Assert.Equal("Marks not released", detail.Exam.Badge.Label);

        var student = await web.Data.Service<StudentReportService, StudentReportViewModel?>(s => s.GetAsync(sara));
        Assert.DoesNotContain(student!.Results, r => r.Title == "Quiz");
    }

    [Fact]
    public async Task Pages_render_and_dashboard_and_feed_link_to_them()
    {
        var browser = await web.SignInAsync("hala.admin");

        var dashboard = await browser.GetStringAsync("/Admin");
        Assert.Contains("/Admin/Exams?status=AwaitingRelease", dashboard);
        Assert.Contains($"/Admin/Exam/{midterm}", dashboard);

        Assert.Contains("Forces test", await browser.GetStringAsync("/Admin/Exams"));
        await PageSnapshot.SaveAsync(browser, "/Admin/Exams", "admin-exams");

        var page = await browser.GetStringAsync($"/Admin/Exam/{quiz}");
        Assert.Contains("not released yet", page);
        await PageSnapshot.SaveAsync(browser, $"/Admin/Exam/{midterm}", "admin-exam");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Admin/Exam/99999")).StatusCode);
    }
}
