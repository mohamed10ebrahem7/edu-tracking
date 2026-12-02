using System.Net;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class StudentRegistrationTests : IDisposable
{
    private const string Password = "MyPassw0rd";
    private WebApp web = new();

    public void Dispose() => web.Dispose();

    private static Dictionary<string, string> Student(string userName = "sara.new", string? timeZone = "Europe/London") => new()
    {
        ["FullName"] = "Sara New",
        ["UserName"] = userName,
        ["Email"] = "sara@example.com",
        ["GradeLevel"] = "Grade8",
        ["School"] = "Nile School",
        ["TimeZoneId"] = timeZone ?? "",
        ["Password"] = Password,
        ["ConfirmPassword"] = Password
    };

    private static Task<HttpResponseMessage> SignUp(HttpClient browser, Dictionary<string, string> form) =>
        browser.PostFormAsync("/Account/RegisterStudent", "/Account/RegisterStudent", form);

    [Fact]
    public async Task Student_signs_up_and_lands_in_the_portal()
    {
        var browser = web.Browser();
        Assert.Contains("Create an account", await browser.GetStringAsync("/Account/Login"));

        var response = await SignUp(browser, Student());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Student", response.Headers.Location!.ToString());
        var portal = await browser.GetStringAsync("/Student");
        Assert.Contains("Welcome back, Sara", portal);
        Assert.Contains("Grade 8", portal);

        var user = await web.Data.Db(db => db.Users.SingleAsync(u => u.UserName == "sara.new"));
        Assert.True(user.IsSelfRegistered);
        Assert.False(user.MustChangePassword);
        Assert.True(user.IsActive);
        Assert.Equal("Europe/London", user.TimeZoneId);
        var student = await web.Data.Db(db => db.Students.SingleAsync(s => s.UserId == user.Id));
        Assert.Equal(GradeLevel.Grade8, student.GradeLevel);
        Assert.Equal("Nile School", student.School);

        // The new account signs in with the password it chose.
        await web.SignInAsync("sara.new", Password);
    }

    [Fact]
    public async Task A_new_student_finds_classes_for_their_grade()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math);
        await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, GradeLevel.Grade8, title: "Algebra 8");
        var browser = web.Browser();
        await SignUp(browser, Student());

        Assert.Contains("Algebra 8", await browser.GetStringAsync("/Student/Classes"));
    }

    [Fact]
    public async Task Taken_usernames_mismatched_passwords_and_unknown_zones_are_refused()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali");   // username sara.ali

        var taken = await SignUp(web.Browser(), Student("sara.ali"));
        Assert.Contains("That username is already taken", await taken.Content.ReadAsStringAsync());

        var mismatch = Student("other.one");
        mismatch["ConfirmPassword"] = "Different1";
        Assert.Contains("The two passwords do not match", await (await SignUp(web.Browser(), mismatch)).Content.ReadAsStringAsync());

        Assert.Contains("Pick a time zone from the list", await (await SignUp(web.Browser(), Student("third.one", "Mars/Olympus"))).Content.ReadAsStringAsync());

        var weak = Student("fourth.one");
        weak["Password"] = weak["ConfirmPassword"] = "alllowercase";
        Assert.Equal(HttpStatusCode.OK, (await SignUp(web.Browser(), weak)).StatusCode);

        Assert.Equal(1, await web.Data.Db(db => db.Students.CountAsync()));
    }

    [Fact]
    public async Task With_approval_required_the_account_waits_for_an_admin()
    {
        web.Dispose();
        web = new WebApp(new() { ["Registration:RequireApproval"] = "true" });

        var response = await SignUp(web.Browser(), Student());
        Assert.Contains("The school checks new accounts", await response.Content.ReadAsStringAsync());

        var user = await web.Data.Db(db => db.Users.SingleAsync(u => u.UserName == "sara.new"));
        Assert.True(user.AwaitingApproval);
        Assert.False(user.IsActive);

        var right = await web.Browser().PostFormAsync("/Account/Login", "/Account/Login",
            new() { ["UserName"] = "sara.new", ["Password"] = Password });
        Assert.Contains("waiting for the school to approve it", await right.Content.ReadAsStringAsync());

        var wrong = await web.Browser().PostFormAsync("/Account/Login", "/Account/Login",
            new() { ["UserName"] = "sara.new", ["Password"] = "WrongPass1" });
        var wrongHtml = await wrong.Content.ReadAsStringAsync();
        Assert.Contains("Invalid username or password", wrongHtml);
        Assert.DoesNotContain("waiting", wrongHtml);
    }

    [Fact]
    public async Task Sign_up_can_be_switched_off()
    {
        web.Dispose();
        web = new WebApp(new() { ["Registration:Enabled"] = "false" });

        Assert.Contains("Sign-up is closed", await web.Browser().GetStringAsync("/Account/RegisterStudent"));
        var antiforgeryPage = "/Account/Login";
        var posted = await web.Browser().PostFormAsync(antiforgeryPage, "/Account/RegisterStudent", Student());
        Assert.Contains("Sign-up is closed", await posted.Content.ReadAsStringAsync());
        Assert.Equal(0, await web.Data.Db(db => db.Students.CountAsync()));
    }

    [Fact]
    public async Task Sign_ups_are_rate_limited_per_address()
    {
        web.Dispose();
        web = new WebApp(new() { ["Registration:PermitLimit"] = "2" });

        Assert.Equal(HttpStatusCode.Redirect, (await SignUp(web.Browser(), Student("one.one"))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await SignUp(web.Browser(), Student("two.two"))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SignUp(web.Browser(), Student("three.three"))).StatusCode);
    }

    [Fact]
    public async Task Sign_up_pages_render()
    {
        var browser = web.Browser();
        await PageSnapshot.SaveAsync(browser, "/Account/Register", "register-choose");
        await PageSnapshot.SaveAsync(browser, "/Account/RegisterStudent", "register-student");
    }
}
