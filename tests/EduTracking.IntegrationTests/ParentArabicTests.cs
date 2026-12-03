

namespace EduTracking.IntegrationTests;

/// <summary>Every parent page, full of data, has no English left when shown in Arabic.</summary>
public sealed class ParentArabicTests : IDisposable
{
    private readonly WebApp web = new(new() { ["Localization:DefaultCulture"] = "ar" });

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Parent_pages_are_fully_arabic()
    {
        var world = await ArabicWorld.CreateAsync(web);
        var browser = await web.SignInAsync("parent1");
        var child = world.Student;
        var start = new EduTracking.Domain.Common.WallClock(Seed.Zone)
            .ToUtc(Seed.Tomorrow().AddDays(4), new TimeOnly(9, 0)).ToString("yyyy-MM-ddTHH:mm:ssZ");

        string[] pages =
        [
            "/Parent", $"/Parent/Schedule?child={child}", $"/Parent/Schedule?child={child}&week={Seed.Tomorrow().AddDays(-21):yyyy-MM-dd}",
            $"/Parent/History?child={child}", $"/Parent/Reports?child={child}", $"/Parent/Classes?child={child}",
            $"/Parent/FindClass?child={child}", $"/Parent/Class/{world.JoinedClass}?child={child}",
            $"/Parent/Class/{world.OpenClass}?child={child}", $"/Parent/Class/{world.RequestedClass}?child={child}",
            $"/Parent/Teachers?child={child}", $"/Parent/Teacher/{world.Teacher}?child={child}",
            $"/Parent/Book?teacher={world.Teacher}&start={start}&child={child}",
            "/Parent/AddChild", "/Parent/LinkChild", "/Parent/Account"
        ];

        var failures = new List<string>();
        foreach (var page in pages)
        {
            try
            {
                await ArabicText.AssertArabicAsync(browser, page, ArabicWorld.UserNames);
            }
            catch (Exception e)
            {
                failures.Add(e.Message);
            }
        }

        await PageSnapshot.SaveAsync(browser, "/Parent", "ar-parent-home");
        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
    }
}
