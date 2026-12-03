using EduTracking.Application.Admin;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class AdminSettingsTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid admin;

    public AdminSettingsTests()
    {
        admin = Seed.UserAsync(web.Data, "Hala Admin", AppRoles.Admin).GetAwaiter().GetResult();
    }

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Activity_log_pages_twenty_five_at_a_time_and_filters_by_kind()
    {
        for (var i = 1; i <= 26; i++)
        {
            await Seed.StudentAsync(web.Data, $"Student Number{i:00}");
        }
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math);
        await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");

        var first = await web.Data.Service<AdminSettingsService, AdminActivityLogViewModel>(s => s.GetActivityLogAsync(admin, "admin", null, 1));
        var second = await web.Data.Service<AdminSettingsService, AdminActivityLogViewModel>(s => s.GetActivityLogAsync(admin, "admin", null, 2));
        var classesOnly = await web.Data.Service<AdminSettingsService, AdminActivityLogViewModel>(
            s => s.GetActivityLogAsync(admin, "admin", ActivityKind.Classes, 1));

        Assert.Equal(25, first.Entries.Count);
        Assert.True(first.HasMore);
        Assert.Equal(4, second.Entries.Count);       // 28 accounts + 1 class = 29 events
        Assert.False(second.HasMore);
        Assert.Empty(first.Entries.Select(e => e.Entry).Intersect(second.Entries.Select(e => e.Entry)));
        Assert.Equal("Omar Hassan created the class Algebra (Grade 7)", Assert.Single(classesOnly.Entries).Entry.Title);
    }

    [Fact]
    public async Task Roles_count_active_pending_and_deactivated_accounts()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali");
        await Seed.StudentAsync(web.Data, "New Student", configure: u => u.MustChangePassword = true);
        var gone = await Seed.StudentAsync(web.Data, "Old Student");
        await web.Data.Db(async db =>
        {
            (await db.Users.SingleAsync(u => u.Id == gone)).IsActive = false;
            return await db.SaveChangesAsync();
        });

        var roles = await web.Data.Service<AdminSettingsService, AdminRolesViewModel>(s => s.GetRolesAsync("admin"));

        var students = roles.Roles.Single(r => r.Name == AppRoles.Student);
        Assert.Equal((3, 1, 1, 1), (students.Total, students.Active, students.Pending, students.Inactive));
        Assert.Equal(1, roles.Roles.Single(r => r.Name == AppRoles.Admin).Total);
        Assert.Equal(4, roles.Roles.Count);
    }

    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Admin/Subjects")]
    [InlineData("/Admin/CreateSubject")]
    [InlineData("/Admin/Classes")]
    [InlineData("/Admin/Sessions")]
    [InlineData("/Admin/Exams")]
    [InlineData("/Admin/Reports")]
    [InlineData("/Admin/Activity")]
    [InlineData("/Admin/Roles")]
    [InlineData("/Admin/Teachers")]
    [InlineData("/Admin/Students")]
    [InlineData("/Admin/Parents")]
    [InlineData("/Admin/Admins")]
    public async Task Admin_pages_render_without_dead_links(string path)
    {
        var browser = await web.SignInAsync("hala.admin");

        var html = await browser.GetStringAsync(path);

        Assert.DoesNotContain("href=\"#\"", html.Replace("href=\"#usersMenu\"", ""));
        if (path is "/Admin/Activity" or "/Admin/Roles")
        {
            await PageSnapshot.SaveAsync(browser, path, "admin" + path.Replace("/Admin", "").Replace('/', '-').ToLowerInvariant());
        }
    }
}
