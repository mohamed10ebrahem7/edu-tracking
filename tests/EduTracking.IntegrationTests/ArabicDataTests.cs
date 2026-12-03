using System.Globalization;
using EduTracking.Application.Admin;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Identity;
using EduTracking.Web.Infrastructure;

namespace EduTracking.IntegrationTests;

/// <summary>Arabic subject names and name search that ignores how a name is spelled.</summary>
public sealed class ArabicDataTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private int math;
    private int science;

    public async Task InitializeAsync()
    {
        await Seed.UserAsync(app, "Hala Admin", AppRoles.Admin);
        math = await Seed.SubjectAsync(app, "Mathematics", "MATH", "الرياضيات");
        science = await Seed.SubjectAsync(app, "Science", "SCI");
        var teacher = await Seed.TeacherAsync(app, math, "مصطفى إبراهيم", userName: "teacher1");
        await Seed.TeacherAsync(app, science, "Nour Adel");
        await Seed.StudentAsync(app, "أحمد علي", GradeLevel.Grade7, u => u.UserName = "student1");
        await Seed.StudentAsync(app, "فاطمة حسن", GradeLevel.Grade7, u => u.UserName = "student2");
        await Seed.StudentAsync(app, "Sara Ali");
        await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private static async Task<T> In<T>(CultureInfo culture, Func<Task<T>> action)
    {
        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
        try
        {
            return await action();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = previous;
        }
    }

    private static Task<T> Arabic<T>(Func<Task<T>> action) => In(AppCultures.CreateArabic(), action);
    private static Task<T> English<T>(Func<Task<T>> action) => In(new CultureInfo(AppCultures.English), action);

    private Task<AdminClassesViewModel> Classes(ClassFilter filter) =>
        app.Service<AdminClassService, AdminClassesViewModel>(s => s.ListAsync(filter, "admin"));

    private async Task<string[]> Students(string search) =>
        [.. (await app.Service<StudentAdminService, StudentsPageViewModel>(s => s.GetPageAsync(new() { Search = search }, "admin")))
            .Students.Select(s => s.Name)];

    private async Task<string[]> Teachers(string search) =>
        [.. (await app.Service<TeacherAdminService, TeachersPageViewModel>(s => s.GetPageAsync(new() { Search = search }, "admin")))
            .Teachers.Select(t => t.Name)];

    [Fact]
    public async Task Subjects_show_their_arabic_name_on_arabic_pages()
    {
        var arabic = await Arabic(() => Classes(new()));
        var english = await English(() => Classes(new()));

        Assert.Equal("الرياضيات", Assert.Single(arabic.Classes).Subject);
        Assert.Equal("Mathematics", Assert.Single(english.Classes).Subject);

        // A subject with no Arabic name falls back to its English one.
        Assert.Contains(arabic.Subjects, s => s.Id == science && s.Name == "Science");
        Assert.Contains(arabic.Subjects, s => s.Id == math && s.Name == "الرياضيات");
    }

    [Fact]
    public async Task Classes_can_be_found_by_either_subject_name()
    {
        Assert.Single((await Classes(new() { Search = "الرياضيات" })).Classes);
        Assert.Single((await Classes(new() { Search = "Mathematics" })).Classes);
    }

    [Fact]
    public async Task Name_search_ignores_hamza_ta_marbuta_and_alef_maqsura()
    {
        Assert.Equal(["أحمد علي"], await Students("احمد"));
        Assert.Equal(["فاطمة حسن"], await Students("فاطمه"));
        Assert.Equal(["Sara Ali"], await Students("sara"));
        Assert.Equal(["مصطفى إبراهيم"], await Teachers("مصطفي ابراهيم"));
    }

    [Fact]
    public async Task Renaming_a_user_updates_their_search_name()
    {
        await app.Db(async db =>
        {
            var user = db.Users.Single(u => u.FullName == "Sara Ali");
            user.FullName = "سارة إبراهيم";
            return await db.SaveChangesAsync();
        });

        Assert.Equal(["سارة إبراهيم"], await Students("ساره ابراهيم"));
        Assert.Empty(await Students("Sara"));
    }
}
