using System.Text.RegularExpressions;
using EduTracking.Application.Parents;
using EduTracking.Application.Teaching;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed partial class ParentLinkTests : IDisposable
{
    private WebApp web = new();
    private Guid sara;
    private Guid parent;

    public ParentLinkTests()
    {
        sara = Seed.StudentAsync(web.Data, "Sara Ali").GetAwaiter().GetResult();
        parent = Seed.ParentAsync(web.Data, "Mona Ali").GetAwaiter().GetResult();
    }

    public void Dispose() => web.Dispose();

    private Task<GroupResult> Link(string? userName, string? code, Guid? who = null, string relationship = "Mother") =>
        web.Data.Service<ParentLinkService, GroupResult>(s => s.LinkAsync(who ?? parent, userName, code, relationship));

    private async Task<string> NewCode() =>
        (await web.Data.Service<ParentLinkService, (string Code, DateTime ExpiresAtUtc)?>(s => s.CreateCodeAsync(sara)))!.Value.Code;

    [Fact]
    public async Task Student_creates_a_code_and_the_parent_links_with_it()
    {
        var student = await web.SignInAsync("sara.ali");
        await student.PostFormAsync("/Student/Account", "/Student/CreateParentCode", new());
        var account = await student.GetStringAsync("/Student/Account");
        var shown = CodePattern().Match(account);
        Assert.True(shown.Success, "The code should be shown on the student's account page.");
        await PageSnapshot.SaveAsync(student, "/Student/Account", "student-link-code");

        var parentBrowser = await web.SignInAsync("mona.ali");
        var linked = await parentBrowser.PostFormAsync("/Parent/LinkChild", "/Parent/LinkChild", new()
        {
            ["userName"] = "SARA.ALI",                          // any case
            ["code"] = shown.Value.ToLowerInvariant(),          // with the dash, lower case
            ["relationship"] = "Mother"
        });
        Assert.Equal("/Parent", linked.Headers.Location!.ToString());
        Assert.Contains("Sara Ali is now linked to you", await parentBrowser.GetStringAsync("/Parent"));

        var link = await web.Data.Db(db => db.ParentStudents.SingleAsync());
        Assert.Equal((parent, sara, true), (link.ParentId, link.StudentId, link.IsPrimaryContact));
        Assert.Contains("Mona Ali", await student.GetStringAsync("/Student/Account"));
    }

    [Fact]
    public async Task A_code_works_once()
    {
        var code = await NewCode();
        Assert.True((await Link("sara.ali", code)).Succeeded);

        var other = await Seed.ParentAsync(web.Data, "Hana Omar");
        Assert.Equal(ParentLinkService.NoMatch, (await Link("sara.ali", code, other)).Error);
    }

    [Fact]
    public async Task Every_failure_gives_the_same_message()
    {
        var code = await NewCode();

        Assert.Equal(ParentLinkService.NoMatch, (await Link("sara.ali", "WRONG234")).Error);
        Assert.Equal(ParentLinkService.NoMatch, (await Link("nobody.here", code)).Error);
        Assert.Equal(ParentLinkService.NoMatch, (await Link("", code)).Error);
        Assert.Equal(ParentLinkService.NoMatch, (await Link("sara.ali", "")).Error);
        Assert.Equal(0, await web.Data.Db(db => db.ParentStudents.CountAsync()));
    }

    [Fact]
    public async Task Expired_and_cancelled_codes_do_not_work()
    {
        var code = await NewCode();
        await web.Data.Db(async db =>
        {
            (await db.Students.SingleAsync(s => s.UserId == sara)).ParentLinkCodeExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            return await db.SaveChangesAsync();
        });
        Assert.Equal(ParentLinkService.NoMatch, (await Link("sara.ali", code)).Error);

        var fresh = await NewCode();
        await web.Data.Service<ParentLinkService, int>(async s => { await s.CancelCodeAsync(sara); return 0; });
        Assert.Equal(ParentLinkService.NoMatch, (await Link("sara.ali", fresh)).Error);
    }

    [Fact]
    public async Task An_existing_primary_contact_is_kept_and_double_links_are_refused()
    {
        var father = await Seed.ParentAsync(web.Data, "Omar Ali", sara);   // admin-linked, primary contact

        Assert.True((await Link("sara.ali", await NewCode())).Succeeded);
        var links = await web.Data.Db(db => db.ParentStudents.ToListAsync());
        Assert.True(links.Single(l => l.ParentId == father).IsPrimaryContact);
        Assert.False(links.Single(l => l.ParentId == parent).IsPrimaryContact);

        Assert.Equal("Sara Ali is already linked to you.", (await Link("sara.ali", await NewCode())).Error);
    }

    [Fact]
    public async Task With_sign_up_switched_off_linking_is_left_to_the_school()
    {
        web.Dispose();
        web = new WebApp(new() { ["Registration:Enabled"] = "false" });
        sara = await Seed.StudentAsync(web.Data, "Sara Ali");
        parent = await Seed.ParentAsync(web.Data, "Mona Ali");

        // Through the web app, where the Registration settings apply.
        var parentBrowser = await web.SignInAsync("mona.ali");
        Assert.Contains("Linking is done by the school", await parentBrowser.GetStringAsync("/Parent/LinkChild"));
        var posted = await parentBrowser.PostFormAsync("/Parent/Account", "/Parent/LinkChild",
            new() { ["userName"] = "sara.ali", ["code"] = "ABCD2345", ["relationship"] = "Mother" });
        Assert.Contains("Linking is done by the school", await posted.Content.ReadAsStringAsync());

        var student = await web.SignInAsync("sara.ali");
        Assert.DoesNotContain("Create a code", await student.GetStringAsync("/Student/Account"));
    }

    [GeneratedRegex("[A-Z2-9]{4}-[A-Z2-9]{4}")]
    private static partial Regex CodePattern();
}
