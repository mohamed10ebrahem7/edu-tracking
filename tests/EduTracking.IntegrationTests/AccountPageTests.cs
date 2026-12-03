using System.Net;
using EduTracking.Domain.Identity;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class AccountPageTests : IDisposable
{
    private const string NewPassword = "MyOwnPass99";
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    private static string Location(HttpResponseMessage response) => response.Headers.Location?.ToString() ?? "";

    [Fact]
    public async Task Temporary_password_must_be_changed_before_anything_else()
    {
        var id = await Seed.StudentAsync(web.Data, "Sara Ali", configure: u => u.MustChangePassword = true);
        var browser = web.Browser();

        // Signing in goes straight to the change-password page...
        var login = await browser.PostFormAsync("/Account/Login", "/Account/Login",
            new() { ["UserName"] = "sara.ali", ["Password"] = Seed.Password });
        Assert.EndsWith("/Account/ChangePassword", Location(login));

        // ...and every other page bounces back there.
        Assert.EndsWith("/Account/ChangePassword", Location(await browser.GetAsync("/Student")));
        Assert.EndsWith("/Account/ChangePassword", Location(await browser.GetAsync("/Student/Account")));
        Assert.Contains("Choose your password", await browser.GetStringAsync("/Account/ChangePassword"));

        // Re-using the temporary password is refused.
        var same = await browser.PostFormAsync("/Account/ChangePassword", "/Account/ChangePassword", new()
        {
            ["CurrentPassword"] = Seed.Password, ["NewPassword"] = Seed.Password, ["ConfirmPassword"] = Seed.Password
        });
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Contains("different from the current one", await same.Content.ReadAsStringAsync());

        // A real change unlocks the portal at once.
        var changed = await browser.PostFormAsync("/Account/ChangePassword", "/Account/ChangePassword", new()
        {
            ["CurrentPassword"] = Seed.Password, ["NewPassword"] = NewPassword, ["ConfirmPassword"] = NewPassword
        });
        Assert.Equal("/Student", Location(changed));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Student")).StatusCode);

        var flag = await web.Data.Db(db => db.Users.Where(u => u.Id == id).Select(u => u.MustChangePassword).SingleAsync());
        Assert.False(flag);

        // The old password no longer signs in; the new one does.
        var old = await web.Browser().PostFormAsync("/Account/Login", "/Account/Login",
            new() { ["UserName"] = "sara.ali", ["Password"] = Seed.Password });
        Assert.Equal(HttpStatusCode.OK, old.StatusCode);
        await web.SignInAsync("sara.ali", NewPassword);
    }

    [Fact]
    public async Task Sign_out_stays_available_while_a_change_is_required()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali", configure: u => u.MustChangePassword = true);
        var browser = await web.SignInAsync("sara.ali");

        var logout = await browser.PostFormAsync("/Account/ChangePassword", "/Account/Logout", new());

        Assert.EndsWith("/Account/Login", Location(logout));
    }

    [Fact]
    public async Task Wrong_current_password_is_reported()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali");
        var browser = await web.SignInAsync("sara.ali");

        var response = await browser.PostFormAsync("/Account/ChangePassword", "/Account/ChangePassword", new()
        {
            ["CurrentPassword"] = "WrongPass123", ["NewPassword"] = NewPassword, ["ConfirmPassword"] = NewPassword
        });

        Assert.Contains("current password is not correct", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Account_page_shows_the_students_details_and_guardians()
    {
        var student = await Seed.StudentAsync(web.Data, "Sara Ali", GradeLevel.Grade10);
        var parent = await Seed.UserAsync(web.Data, "Mona Ali", AppRoles.Parent);
        await web.Data.Db(db =>
        {
            db.Parents.Add(new Parent { UserId = parent });
            db.ParentStudents.Add(new ParentStudent { ParentId = parent, StudentId = student });
            return db.SaveChangesAsync();
        });
        var browser = await web.SignInAsync("sara.ali");

        var html = await browser.GetStringAsync("/Student/Account");

        Assert.Contains("Grade 10", html);
        Assert.Contains("Cairo School", html);
        Assert.Contains("Mona Ali", html);
        Assert.Contains(EduTracking.Application.Common.Ui.ZoneLabel(Seed.Zone), html);
        await PageSnapshot.SaveAsync(browser, "/Student/Account", "student-account");
        await PageSnapshot.SaveAsync(browser, "/Account/ChangePassword", "change-password");
    }
}
