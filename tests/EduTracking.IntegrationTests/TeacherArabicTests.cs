

namespace EduTracking.IntegrationTests;

/// <summary>Every teacher page, full of data, has no English left when shown in Arabic.</summary>
public sealed class TeacherArabicTests : IDisposable
{
    private readonly WebApp web = new(new() { ["Localization:DefaultCulture"] = "ar" });

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Teacher_pages_are_fully_arabic()
    {
        var world = await ArabicWorld.CreateAsync(web);
        var meetings = await Classroom.SessionIdsAsync(web.Data, world.JoinedClass);
        var browser = await web.SignInAsync("teacher1");

        string[] pages =
        [
            "/Teacher/Schedule", $"/Teacher/Schedule?week={Seed.Tomorrow().AddDays(-21):yyyy-MM-dd}", "/Teacher/Classes",
            "/Teacher/CreateGroup", $"/Teacher/EditGroup/{world.JoinedClass}", $"/Teacher/Group/{world.JoinedClass}",
            $"/Teacher/Group/{world.RequestedClass}", $"/Teacher/Group/{world.PrivateGroup}",
            $"/Teacher/Meeting/{meetings[0]}", $"/Teacher/Meeting/{meetings[^1]}", "/Teacher/Students",
            $"/Teacher/Student/{world.Student}", "/Teacher/Exams", "/Teacher/CreateExam", $"/Teacher/EditExam/{world.Exam}",
            $"/Teacher/Gradebook/{world.Exam}", "/Teacher/Availability"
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

        await PageSnapshot.SaveAsync(browser, "/Teacher/Schedule", "ar-teacher-schedule");
        await PageSnapshot.SaveAsync(browser, $"/Teacher/Meeting/{meetings[0]}", "ar-teacher-meeting");
        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
    }
}
