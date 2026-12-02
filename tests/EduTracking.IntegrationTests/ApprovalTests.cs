using System.Net;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class ApprovalTests : IDisposable
{
    private const string Password = "MyPassw0rd";
    private readonly WebApp web = new(new() { ["Registration:RequireApproval"] = "true" });

    public ApprovalTests()
    {
        Seed.UserAsync(web.Data, "Hala Admin", AppRoles.Admin).GetAwaiter().GetResult();
    }

    public void Dispose() => web.Dispose();

    private async Task<Guid> StudentSignsUp(string userName = "sara.new")
    {
        await web.Browser().PostFormAsync("/Account/RegisterStudent", "/Account/RegisterStudent", new()
        {
            ["FullName"] = "Sara New", ["UserName"] = userName, ["GradeLevel"] = "Grade7", ["TimeZoneId"] = "Africa/Cairo",
            ["Password"] = Password, ["ConfirmPassword"] = Password
        });
        return await web.Data.Db(db => db.Users.Where(u => u.UserName == userName).Select(u => u.Id).SingleAsync());
    }

    private async Task<string> SignInMessage(string userName)
    {
        var response = await web.Browser().PostFormAsync("/Account/Login", "/Account/Login",
            new() { ["UserName"] = userName, ["Password"] = Password });
        return response.StatusCode == HttpStatusCode.Redirect ? "signed in" : await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Admin_sees_the_sign_up_everywhere_and_approving_lets_it_in()
    {
        var id = await StudentSignsUp();
        Assert.Contains("waiting for the school to approve it", await SignInMessage("sara.new"));

        var admin = await web.SignInAsync("hala.admin");
        var approvals = await admin.GetStringAsync("/Admin/Approvals");
        Assert.Contains("Sara New", approvals);
        Assert.Contains("Approval: <strong>required", approvals);
        await PageSnapshot.SaveAsync(admin, "/Admin/Approvals", "admin-approvals");

        var dashboard = await admin.GetStringAsync("/Admin");
        Assert.Contains("Accounts Awaiting Approval", dashboard);
        Assert.Contains("New student account: Sara New (signed up)", dashboard);

        var students = await admin.GetStringAsync("/Admin/Students?status=Awaiting%20approval");
        Assert.Contains("Sara New", students);
        Assert.Contains("Signed up", students);
        Assert.Contains("Approve", students);

        await admin.PostFormAsync("/Admin/Approvals", $"/Admin/Approve/{id}", new());

        Assert.Equal("signed in", await SignInMessage("sara.new"));
        var after = await admin.GetStringAsync("/Admin/Approvals");
        Assert.Contains("Sara New is approved and can sign in", after);
        Assert.Contains("Nobody is waiting", after);
    }

    [Fact]
    public async Task Declined_accounts_stay_out_and_show_as_inactive()
    {
        var id = await StudentSignsUp();
        var admin = await web.SignInAsync("hala.admin");

        await admin.PostFormAsync("/Admin/Approvals", $"/Admin/Decline/{id}", new());

        var user = await web.Data.Db(db => db.Users.SingleAsync(u => u.Id == id));
        Assert.False(user.IsActive);
        Assert.False(user.AwaitingApproval);
        var message = await SignInMessage("sara.new");
        Assert.Contains("Invalid username or password", message);
        Assert.Contains("Sara New", await admin.GetStringAsync("/Admin/Students?status=Inactive"));

        // Declining or approving twice is refused.
        await admin.PostFormAsync("/Admin/Approvals", $"/Admin/Approve/{id}", new());
        Assert.Contains("not waiting for approval", await admin.GetStringAsync("/Admin/Approvals"));
    }

    [Fact]
    public async Task A_child_added_by_a_parent_shows_who_added_them()
    {
        await Seed.ParentAsync(web.Data, "Hana Omar");
        var parent = await web.SignInAsync("hana.omar");
        await parent.PostFormAsync("/Parent/AddChild", "/Parent/AddChild", new()
        {
            ["Form.FullName"] = "Ali Omar", ["Form.UserName"] = "ali.omar", ["Form.Relationship"] = "Mother",
            ["Form.GradeLevel"] = "Grade9", ["Form.TimeZoneId"] = "Africa/Cairo",
            ["Form.Password"] = "ChildPass1", ["Form.ConfirmPassword"] = "ChildPass1"
        });

        var admin = await web.SignInAsync("hala.admin");
        var approvals = await admin.GetStringAsync("/Admin/Approvals");
        Assert.Contains("Ali Omar", approvals);
        Assert.Contains("Added by Hana Omar", approvals);
        Assert.Contains("Grade 9", approvals);

        var id = await web.Data.Db(db => db.Users.Where(u => u.UserName == "ali.omar").Select(u => u.Id).SingleAsync());
        await admin.PostFormAsync("/Admin/Approvals", $"/Admin/Approve/{id}", new());
        Assert.Contains("Ali Omar", await parent.GetStringAsync("/Parent"));
    }
}
