using System.Net;
using EduTracking.Domain;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class ParentRegistrationTests : IDisposable
{
    private const string Password = "MyPassw0rd";
    private WebApp web = new();

    public void Dispose() => web.Dispose();

    private static Dictionary<string, string> Parent(string email = "mona@example.com") => new()
    {
        ["FullName"] = "Mona Ali",
        ["UserName"] = "mona.ali",
        ["Email"] = email,
        ["TimeZoneId"] = "Africa/Cairo",
        ["Password"] = Password,
        ["ConfirmPassword"] = Password
    };

    private static Dictionary<string, string> Child(string userName = "sara.ali", string grade = "Grade7") => new()
    {
        ["Form.FullName"] = "Sara Ali",
        ["Form.UserName"] = userName,
        ["Form.Relationship"] = "Mother",
        ["Form.GradeLevel"] = grade,
        ["Form.School"] = "Nile School",
        ["Form.TimeZoneId"] = "Africa/Cairo",
        ["Form.Password"] = "ChildPass1",
        ["Form.ConfirmPassword"] = "ChildPass1"
    };

    private async Task<HttpClient> SignedUpParent()
    {
        var browser = web.Browser();
        var response = await browser.PostFormAsync("/Account/RegisterParent", "/Account/RegisterParent", Parent());
        Assert.Equal("/Parent", response.Headers.Location!.ToString());
        return browser;
    }

    [Fact]
    public async Task Parent_signs_up_and_is_invited_to_add_a_child()
    {
        var browser = await SignedUpParent();

        var home = await browser.GetStringAsync("/Parent");
        Assert.Contains("No child is linked to your account yet", home);
        Assert.Contains("/Parent/AddChild", home);

        var user = await web.Data.Db(db => db.Users.SingleAsync(u => u.UserName == "mona.ali"));
        Assert.True(user.IsSelfRegistered);
        Assert.Equal("mona@example.com", user.Email);
        Assert.True(await web.Data.Db(db => db.Parents.AnyAsync(p => p.UserId == user.Id)));
    }

    [Fact]
    public async Task Parents_must_give_an_email()
    {
        var response = await web.Browser().PostFormAsync("/Account/RegisterParent", "/Account/RegisterParent", Parent(email: ""));
        Assert.Contains("Parents need an email", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Parent_creates_a_childs_account_which_is_linked_and_can_sign_in()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var teacher = await Seed.TeacherAsync(web.Data, math);
        await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        var browser = await SignedUpParent();
        await PageSnapshot.SaveAsync(browser, "/Parent/AddChild", "parent-addchild");

        var added = await browser.PostFormAsync("/Parent/AddChild", "/Parent/AddChild", Child());
        Assert.Equal("/Parent", added.Headers.Location!.ToString());

        var home = await browser.GetStringAsync("/Parent");
        Assert.Contains("Sara Ali", home);
        Assert.Contains("is ready. They sign in as sara.ali", home);
        Assert.Contains("Algebra", await browser.GetStringAsync("/Parent/FindClass"));

        var link = await web.Data.Db(db => db.ParentStudents.Include(l => l.Student).ThenInclude(s => s.User).SingleAsync());
        Assert.Equal("Mother", link.Relationship);
        Assert.True(link.IsPrimaryContact);
        Assert.True(link.Student.User.IsSelfRegistered);
        Assert.False(link.Student.User.MustChangePassword);

        var child = await web.SignInAsync("sara.ali", "ChildPass1");
        Assert.Contains("Mona Ali", await child.GetStringAsync("/Student/Account"));
    }

    [Fact]
    public async Task A_taken_username_for_the_child_is_refused()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali");
        var browser = await SignedUpParent();

        var response = await browser.PostFormAsync("/Parent/AddChild", "/Parent/AddChild", Child("sara.ali"));

        Assert.Contains("That username is already taken", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, await web.Data.Db(db => db.ParentStudents.CountAsync()));
    }

    [Fact]
    public async Task Admin_created_parents_can_add_children_too()
    {
        await Seed.ParentAsync(web.Data, "Hana Omar");
        var browser = await web.SignInAsync("hana.omar");

        await browser.PostFormAsync("/Parent/AddChild", "/Parent/AddChild", Child("ali.omar", "Grade9"));

        Assert.Contains("Grade 9", await browser.GetStringAsync("/Parent"));
    }

    [Fact]
    public async Task With_approval_required_a_new_child_waits_and_is_listed_as_waiting()
    {
        web.Dispose();
        web = new WebApp(new() { ["Registration:RequireApproval"] = "true" });
        await Seed.ParentAsync(web.Data, "Hana Omar");   // an approved parent
        var browser = await web.SignInAsync("hana.omar");

        var added = await browser.PostFormAsync("/Parent/AddChild", "/Parent/AddChild", Child());
        Assert.Equal("/Parent/Account", added.Headers.Location!.ToString());

        var account = await browser.GetStringAsync("/Parent/Account");
        Assert.Contains("Waiting for the school to approve: Sara Ali", account);
        Assert.Contains("No child is linked to your account yet", await browser.GetStringAsync("/Parent"));
        var child = await web.Data.Db(db => db.Users.SingleAsync(u => u.UserName == "sara.ali"));
        Assert.True(child.AwaitingApproval);
        Assert.False(child.IsActive);
    }

    [Fact]
    public async Task With_sign_up_switched_off_parents_cannot_add_children()
    {
        web.Dispose();
        web = new WebApp(new() { ["Registration:Enabled"] = "false" });
        await Seed.ParentAsync(web.Data, "Hana Omar");
        var browser = await web.SignInAsync("hana.omar");

        Assert.Contains("The school creates student accounts", await browser.GetStringAsync("/Parent/AddChild"));
        var posted = await browser.PostFormAsync("/Parent/Account", "/Parent/AddChild", Child());
        Assert.Contains("The school creates student accounts", await posted.Content.ReadAsStringAsync());
        Assert.False(await web.Data.Db(db => db.Users.AnyAsync(u => u.UserName == "sara.ali")));
    }
}
