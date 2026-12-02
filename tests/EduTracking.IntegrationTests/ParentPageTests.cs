using System.Net;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class ParentPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Parent_signs_in_and_sees_their_children_and_account()
    {
        var sara = await Seed.StudentAsync(web.Data, "Sara Ali", GradeLevel.Grade7);
        var omar = await Seed.StudentAsync(web.Data, "Omar Ali", GradeLevel.Grade9);
        await Seed.ParentAsync(web.Data, "Mona Ali", sara, omar);
        var browser = await web.SignInAsync("mona.ali");

        var home = await browser.GetStringAsync("/Parent");
        Assert.Contains("Parent Portal", home);
        Assert.Contains("Sara Ali", home);
        Assert.Contains("Omar Ali", home);
        Assert.Contains("Parent of Omar and Sara", home);
        await PageSnapshot.SaveAsync(browser, "/Parent", "parent-home");

        var account = await browser.GetStringAsync("/Parent/Account");
        Assert.Contains("Primary contact", account);
        await PageSnapshot.SaveAsync(browser, "/Parent/Account", "parent-account");
    }

    [Fact]
    public async Task Parent_without_children_is_told_to_ask_the_school()
    {
        await Seed.ParentAsync(web.Data, "Mona Ali");
        var browser = await web.SignInAsync("mona.ali");

        Assert.Contains("No child is linked to your account yet", await browser.GetStringAsync("/Parent"));
    }

    [Fact]
    public async Task Students_cannot_open_the_parent_portal()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali");
        var browser = await web.SignInAsync("sara.ali");

        var response = await browser.GetAsync("/Parent");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location!.ToString());
    }
}
