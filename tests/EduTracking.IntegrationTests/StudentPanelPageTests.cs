using System.Net;

namespace EduTracking.IntegrationTests;

public sealed class StudentPanelPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Student_signs_in_and_lands_on_their_portal()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali", Domain.GradeLevel.Grade8);
        var browser = await web.SignInAsync("sara.ali");

        var response = await browser.GetAsync("/Student");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Student Portal", html);
        Assert.Contains("Welcome back, Sara", html);
        Assert.Contains("Grade 8", html);
        await PageSnapshot.SaveAsync(browser, "/Student", "student-home");
    }

    [Fact]
    public async Task Other_roles_cannot_open_the_student_portal()
    {
        await Seed.TeacherAsync(web.Data, await Seed.SubjectAsync(web.Data), "Omar Hassan");
        var browser = await web.SignInAsync("omar.hassan");

        var response = await browser.GetAsync("/Student");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Anonymous_visitors_are_sent_to_sign_in()
    {
        var response = await web.Browser().GetAsync("/Student");
        Assert.Contains("/Account/Login", response.Headers.Location!.ToString());
    }
}
