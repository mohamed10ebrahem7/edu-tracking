

namespace EduTracking.IntegrationTests;

/// <summary>Every student page, full of data, has no English left when shown in Arabic.</summary>
public sealed class StudentArabicTests : IDisposable
{
    private readonly WebApp web = new(new() { ["Localization:DefaultCulture"] = "ar" });

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Student_pages_are_fully_arabic()
    {
        var world = await ArabicWorld.CreateAsync(web);
        var browser = await web.SignInAsync("student1");
        var start = new EduTracking.Domain.Common.WallClock(Seed.Zone)
            .ToUtc(Seed.Tomorrow().AddDays(4), new TimeOnly(9, 0)).ToString("yyyy-MM-ddTHH:mm:ssZ");

        string[] pages =
        [
            "/Student", "/Student/Classes", $"/Student/Class/{world.JoinedClass}", $"/Student/Class/{world.OpenClass}",
            $"/Student/Class/{world.RequestedClass}", $"/Student/Class/{world.PrivateGroup}", "/Student/MyClasses",
            "/Student/Schedule", $"/Student/Schedule?week={Seed.Tomorrow().AddDays(-21):yyyy-MM-dd}", "/Student/History",
            "/Student/Reports", "/Student/Account", "/Student/Teachers", $"/Student/Teacher/{world.Teacher}",
            $"/Student/Book?teacher={world.Teacher}&start={start}"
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

        await PageSnapshot.SaveAsync(browser, "/Student", "ar-student-home");
        await PageSnapshot.SaveAsync(browser, "/Student/MyClasses", "ar-student-classes");
        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
    }
}
