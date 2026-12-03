using EduTracking.Domain.Identity;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

/// <summary>Every admin page, full of data, has no English left when shown in Arabic.</summary>
public sealed class AdminArabicTests : IDisposable
{
    private readonly WebApp web = new(new() { ["Localization:DefaultCulture"] = "ar" });

    /// <summary>The account the app seeds on first start in Development: its name and email are data.</summary>
    private static readonly string[] SeededAdmin = ["System", "Administrator", "SA", "admin", "edu", "tracking", "local"];

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Admin_pages_are_fully_arabic()
    {
        var world = await ArabicWorld.CreateAsync(web);
        var admin = await Seed.UserAsync(web.Data, "مدير المدرسة", AppRoles.Admin, u => u.UserName = "admin1");
        // A child a parent signed up, waiting for the school to approve it.
        await Seed.StudentAsync(web.Data, "ليلى حسن", GradeLevel.Grade5, u =>
        {
            u.UserName = "friend2";
            u.IsSelfRegistered = true;
            u.IsActive = false;
            u.AwaitingApproval = true;
        });
        await web.Data.Db(db =>
        {
            foreach (var s in db.Students.Where(s => s.School == "Cairo School"))
            {
                s.School = "مدرسة القاهرة";
            }
            return db.SaveChangesAsync();
        });
        var browser = await web.SignInAsync("admin1");

        string[] pages =
        [
            "/Admin", "/Admin/Approvals", "/Admin/Subjects", "/Admin/CreateSubject", $"/Admin/EditSubject/{world.Math}", "/Admin/Classes", $"/Admin/Class/{world.JoinedClass}", $"/Admin/Class/{world.PrivateGroup}",
            "/Admin/Sessions", $"/Admin/Sessions?week={Seed.Tomorrow().AddDays(-21):yyyy-MM-dd}", "/Admin/Exams",
            $"/Admin/Exam/{world.Exam}", "/Admin/Reports", "/Admin/Activity", "/Admin/Roles",
            "/Admin/Teachers", "/Admin/CreateTeacher", $"/Admin/EditTeacher/{world.Teacher}",
            "/Admin/Students", "/Admin/CreateStudent", $"/Admin/EditStudent/{world.Student}",
            "/Admin/Parents", "/Admin/CreateParent", $"/Admin/EditParent/{world.Parent}",
            "/Admin/Admins", "/Admin/CreateAdmin", $"/Admin/EditAdmin/{admin}"
        ];

        var failures = new List<string>();
        foreach (var page in pages)
        {
            try
            {
                await ArabicText.AssertArabicAsync(browser, page, [.. ArabicWorld.UserNames, "friend2", .. SeededAdmin]);
            }
            catch (Exception e)
            {
                failures.Add(e.Message);
            }
        }

        await PageSnapshot.SaveAsync(browser, "/Admin", "ar-admin-dashboard");
        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
    }
}
