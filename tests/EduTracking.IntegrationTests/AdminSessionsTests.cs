using EduTracking.Application.Admin;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Identity;

namespace EduTracking.IntegrationTests;

public sealed class AdminSessionsTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid admin;
    private Guid omar;
    private Guid nour;
    private Guid sara;
    private int algebra;
    private int physics;

    public AdminSessionsTests()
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
        algebra = await Seed.ClassAsync(web.Data, omar, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        physics = await Seed.ClassAsync(web.Data, nour, science, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Physics", hour: 10);
        await Classroom.JoinAsync(web.Data, sara, algebra);
        await Classroom.JoinAsync(web.Data, sara, physics);
    }

    public void Dispose() => web.Dispose();

    private Task<AdminSessionsViewModel> Page(Guid? teacher = null, string? status = null, DateOnly? week = null) =>
        web.Data.Service<AdminSessionsService, AdminSessionsViewModel>(s => s.GetAsync(admin, "admin", week ?? Seed.Tomorrow(), teacher, status));

    [Fact]
    public async Task Week_lists_every_teachers_meetings_and_filters_by_teacher()
    {
        var week = await Page();
        Assert.Equal(["Physics", "Algebra"], week.Meetings.Select(m => m.ClassName));   // 10:00 before 16:00
        Assert.Equal("Algebra", Assert.Single((await Page(omar)).Meetings).ClassName);

        var cancelled = (await Classroom.SessionIdsAsync(web.Data, algebra))[0];
        await web.Data.Service<TeacherMeetingService, GroupResult>(s => s.CancelAsync(omar, cancelled, "Holiday"));
        Assert.Equal("Algebra", Assert.Single((await Page(status: AdminSessionsViewModel.Cancelled)).Meetings).ClassName);
        Assert.Equal("Physics", Assert.Single((await Page(status: AdminSessionsViewModel.Upcoming)).Meetings).ClassName);
    }

    [Fact]
    public async Task Needs_attention_lists_every_unfinished_past_meeting_whatever_the_week()
    {
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 3);
        await Classroom.ShiftIntoPastAsync(web.Data, physics, 1);
        var physicsFirst = (await Classroom.SessionIdsAsync(web.Data, physics))[0];
        await web.Data.Service<TeacherMeetingService, GroupResult>(s => s.SaveAttendanceAsync(nour, physicsFirst,
            [new AttendanceInput { StudentId = sara, Attendance = AttendanceStatus.Present }]));
        await web.Data.Service<TeacherMeetingService, GroupResult>(s => s.SaveReportAsync(nour, physicsFirst, "Forces", null));

        var all = await Page(status: AdminSessionsViewModel.NeedsAttention, week: new DateOnly(2020, 1, 6));

        Assert.Equal(3, all.Meetings.Count);
        Assert.All(all.Meetings, m => Assert.Equal("Algebra", m.ClassName));
        Assert.Equal("3", all.Stats.Single(s => s.Label == "Needs attention").Value);
        Assert.Empty((await Page(nour, AdminSessionsViewModel.NeedsAttention)).Meetings);
    }

    [Fact]
    public async Task Sessions_page_renders_and_the_dashboard_links_to_it()
    {
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 1);
        var browser = await web.SignInAsync("hala.admin");

        Assert.Contains("/Admin/Sessions?status=NeedsAttention", await browser.GetStringAsync("/Admin"));
        var html = await browser.GetStringAsync("/Admin/Sessions?status=NeedsAttention");
        Assert.Contains("Past meetings missing attendance or a report", html);
        Assert.Contains("No attendance", html);
        await PageSnapshot.SaveAsync(browser, $"/Admin/Sessions?week={Seed.Tomorrow():yyyy-MM-dd}", "admin-sessions");
    }
}
