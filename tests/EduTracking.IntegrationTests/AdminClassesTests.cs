using System.Net;
using EduTracking.Application.Admin;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Identity;

namespace EduTracking.IntegrationTests;

public sealed class AdminClassesTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid admin;
    private Guid omar;
    private Guid nour;
    private Guid sara;
    private int math;
    private int science;
    private int algebra;

    public AdminClassesTests()
    {
        SetUp().GetAwaiter().GetResult();
    }

    private async Task SetUp()
    {
        admin = await Seed.UserAsync(web.Data, "Hala Admin", AppRoles.Admin);
        math = await Seed.SubjectAsync(web.Data);
        science = await Seed.SubjectAsync(web.Data, "Science", "SCI");
        omar = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        nour = await Seed.TeacherAsync(web.Data, science, "Nour Adel");
        sara = await Seed.StudentAsync(web.Data, "Sara Ali");
        var ali = await Seed.StudentAsync(web.Data, "Ali Omar");
        var parent = await Seed.ParentAsync(web.Data, "Mona Ali", ali);

        algebra = await Seed.ClassAsync(web.Data, omar, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra", maxStudents: 3);
        await Seed.ClassAsync(web.Data, nour, science, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, GradeLevel.Grade9, title: "Physics 9", hour: 10);
        await Classroom.JoinAsync(web.Data, sara, algebra);
        await web.Data.Service<StudentClassService, GroupResult>(s => s.RequestToJoinAsync(ali, algebra, "Please", parent));
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 2);
    }

    public void Dispose() => web.Dispose();

    private Task<AdminClassesViewModel> List(ClassFilter filter) =>
        web.Data.Service<AdminClassService, AdminClassesViewModel>(s => s.ListAsync(filter, "admin"));

    [Fact]
    public async Task Lists_every_teachers_classes_with_filters()
    {
        Assert.Equal(2, (await List(new())).Classes.Count);
        Assert.Equal("Algebra", Assert.Single((await List(new() { TeacherId = omar })).Classes).Name);
        Assert.Equal("Physics 9", Assert.Single((await List(new() { SubjectId = science })).Classes).Name);
        Assert.Equal("Physics 9", Assert.Single((await List(new() { GradeLevel = GradeLevel.Grade9 })).Classes).Name);
        Assert.Equal("Algebra", Assert.Single((await List(new() { Search = "Omar" })).Classes).Name);

        var row = (await List(new() { TeacherId = omar })).Classes.Single();
        Assert.Equal(1, row.Members);
        Assert.Equal(1, row.Pending);
        Assert.Equal(2, row.MeetingsHeld);
        Assert.Equal(2, row.MeetingsLeft);
    }

    [Fact]
    public async Task Lists_page_ten_at_a_time()
    {
        for (var hour = 11; hour <= 19; hour++)
        {
            await Seed.ClassAsync(web.Data, nour, science, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: $"Extra {hour}", hour: hour);
        }

        var first = await List(new());
        var second = await List(new() { Page = 2 });

        Assert.Equal(11, first.Page.TotalItems);
        Assert.Equal(10, first.Classes.Count);
        Assert.Single(second.Classes);
    }

    [Fact]
    public async Task Class_page_shows_students_requests_and_what_each_meeting_is_missing()
    {
        var sessions = await Classroom.SessionIdsAsync(web.Data, algebra);
        await Classroom.MarkAsync(web.Data, sessions[1], sara, AttendanceStatus.Present);
        await Classroom.ReportAsync(web.Data, sessions[1], "Equations", null);
        await web.Data.Db(async db =>
        {
            (await db.Sessions.FindAsync(sessions[1]))!.Status = SessionStatus.Completed;
            return await db.SaveChangesAsync();
        });

        var detail = await web.Data.Service<AdminClassService, AdminClassDetailViewModel?>(s => s.GetAsync(algebra, admin, "admin"));

        Assert.Equal("Omar Hassan", detail!.Teacher);
        Assert.Equal("Sara Ali", Assert.Single(detail.Roster).Name);
        var request = Assert.Single(detail.PendingRequests);
        Assert.Equal("Mona Ali", request.SentBy);
        Assert.Equal(4, detail.Meetings.Count);
        Assert.Equal("No attendance", detail.Meetings[0].Badge.Label);
        Assert.Equal((1, 1), (detail.Meetings[1].Marked, detail.Meetings[1].Expected));
        Assert.Equal("Completed", detail.Meetings[1].Badge.Label);
        Assert.Equal("Upcoming", detail.Meetings[2].Badge.Label);
    }

    [Fact]
    public async Task Pages_render_feed_links_work_and_only_admins_get_in()
    {
        var browser = await web.SignInAsync("hala.admin");

        var list = await browser.GetStringAsync("/Admin/Classes");
        Assert.Contains("Algebra", list);
        Assert.Contains("Physics 9", list);
        await PageSnapshot.SaveAsync(browser, "/Admin/Classes", "admin-classes");

        var dashboard = await browser.GetStringAsync("/Admin");
        Assert.Contains($"href=\"/Admin/Class/{algebra}\"", dashboard);
        var page = await browser.GetAsync($"/Admin/Class/{algebra}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("by Mona Ali (parent)", await page.Content.ReadAsStringAsync());
        await PageSnapshot.SaveAsync(browser, $"/Admin/Class/{algebra}", "admin-class");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Admin/Class/99999")).StatusCode);

        var teacher = await web.SignInAsync("omar.hassan");
        Assert.Contains("/Account/AccessDenied", (await teacher.GetAsync("/Admin/Classes")).Headers.Location!.ToString());
    }
}
