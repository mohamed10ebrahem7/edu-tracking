using EduTracking.Application.Admin;
using EduTracking.Application.Common;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Identity;

namespace EduTracking.IntegrationTests;

public sealed class AdminDashboardTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid admin;
    private Guid teacher;
    private Guid sara;

    public AdminDashboardTests()
    {
        SetUp().GetAwaiter().GetResult();
    }

    private async Task SetUp()
    {
        admin = await Seed.UserAsync(web.Data, "Hala Admin", AppRoles.Admin);
        var math = await Seed.SubjectAsync(web.Data);
        teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        sara = await Seed.StudentAsync(web.Data, "Sara Ali");
        var ali = await Seed.StudentAsync(web.Data, "Ali Omar");
        await Seed.ParentAsync(web.Data, "Mona Ali", sara);

        var algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra", weeks: 4);
        await Classroom.JoinAsync(web.Data, sara, algebra);
        await web.Data.Service<StudentClassService, GroupResult>(s => s.RequestToJoinAsync(ali, algebra, null, ali));
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 1);   // one meeting happened, nothing recorded yet

        var quiz = await Classroom.ExamAsync(web.Data, teacher, math, "Fractions quiz", DateTime.UtcNow.AddDays(-2));
        await Classroom.MarkExamAsync(web.Data, quiz, sara, 70);
    }

    public void Dispose() => web.Dispose();

    private Task<AdminDashboardViewModel> Dashboard(string? role = null) =>
        web.Data.Service<AdminDashboardService, AdminDashboardViewModel>(s => s.GetAsync(admin, "admin", role));

    private static StatCard Stat(AdminDashboardViewModel d, string label) => d.Stats.Single(s => s.Label == label);

    [Fact]
    public async Task Figures_come_from_the_database()
    {
        var d = await Dashboard();

        Assert.Equal("5", Stat(d, "Total Users").Value);
        Assert.Equal("+5 this month", Stat(d, "Total Users").Trend);
        Assert.Equal("2", Stat(d, "Students").Value);
        Assert.Equal("1", Stat(d, "Teachers").Value);
        Assert.Equal("1", Stat(d, "Parents").Value);
        Assert.Equal([2, 1, 1, 1], d.Distribution.Slices.Select(s => s.Count));
        Assert.Equal(5, d.Distribution.DisplayTotal);

        Assert.Equal("1", d.SystemOverview.Single(o => o.Title == "Join Requests Waiting").Detail);
        Assert.Equal("1", d.SystemOverview.Single(o => o.Title == "Meetings Needing Attention").Detail);
    }

    [Fact]
    public async Task Activity_feed_lists_real_events_newest_first()
    {
        var feed = await web.Data.Service<AdminActivityService, IReadOnlyList<ActivityEntry>>(s => s.GetAsync(50));

        Assert.Contains(feed, e => e.Title == "New student account: Sara Ali");
        Assert.Contains(feed, e => e.Title == "Omar Hassan created the class Algebra (Grade 7)");
        Assert.Contains(feed, e => e.Title == "Ali Omar asked to join Algebra");
        Assert.Contains(feed, e => e.Title == "Omar Hassan let Sara Ali into Algebra");
        Assert.Contains(feed, e => e.Title == "Omar Hassan released the results of “Fractions quiz”");
        Assert.Equal(feed.OrderByDescending(e => e.AtUtc).Select(e => e.Title), feed.Select(e => e.Title));

        var accountsOnly = await web.Data.Service<AdminActivityService, IReadOnlyList<ActivityEntry>>(s => s.GetAsync(50, kind: ActivityKind.Accounts));
        Assert.Equal(5, accountsOnly.Count);
        Assert.All(accountsOnly, e => Assert.Equal(ActivityKind.Accounts, e.Kind));
    }

    [Fact]
    public async Task Taking_attendance_shows_in_the_feed_and_clears_attention()
    {
        var sessions = await web.Data.Db(db => Task.FromResult(db.Sessions.OrderBy(s => s.StartUtc).Select(s => s.Id).ToList()));
        await web.Data.Service<TeacherMeetingService, GroupResult>(s => s.SaveAttendanceAsync(teacher, sessions[0],
            [new AttendanceInput { StudentId = sara, Attendance = AttendanceStatus.Present }]));
        await web.Data.Service<TeacherMeetingService, GroupResult>(s => s.SaveReportAsync(teacher, sessions[0], "Equations", null));

        var d = await Dashboard();

        Assert.Contains(d.RecentActivities, a => a.Title.StartsWith("Omar Hassan took attendance for Algebra"));
        Assert.Equal("0", d.SystemOverview.Single(o => o.Title == "Meetings Needing Attention").Detail);
    }

    [Fact]
    public async Task Recent_users_are_newest_first_and_filter_by_role()
    {
        var all = await Dashboard();
        Assert.Equal("Mona Ali", all.RecentUsers[0].Name);
        Assert.Equal("EditParent", all.RecentUsers[0].EditAction);

        var students = await Dashboard("student");
        Assert.Equal(["Ali Omar", "Sara Ali"], students.RecentUsers.Select(u => u.Name));
        Assert.Equal("Student", students.RecentUsersRole);
    }

    [Fact]
    public async Task Dashboard_page_shows_real_data_and_none_of_the_old_placeholders()
    {
        var browser = await web.SignInAsync("hala.admin");
        var html = await browser.GetStringAsync("/Admin");

        Assert.Contains("Sara Ali", html);
        Assert.Contains("Omar Hassan created the class Algebra", html);
        Assert.DoesNotContain("John Doe", html);
        Assert.DoesNotContain(">532<", html);   // the old placeholder figure; a bare "532" can occur inside random ids
        Assert.DoesNotContain("href=\"#\"", html.Split("panel-sidebar")[^1].Split("</aside>")[^1]);   // no dead links in the page body
        await PageSnapshot.SaveAsync(browser, "/Admin", "admin-dashboard");

        Assert.Contains("Ali Omar", await browser.GetStringAsync("/Admin?role=Student"));
    }
}
