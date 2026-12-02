using System.Net;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class ParentClassesTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid sara;
    private Guid omar;
    private Guid parent;
    private Guid teacher;
    private int algebra;
    private int grade9;

    public ParentClassesTests()
    {
        SetUp().GetAwaiter().GetResult();
    }

    private async Task SetUp()
    {
        var math = await Seed.SubjectAsync(web.Data);
        teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        algebra = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        grade9 = await Seed.ClassAsync(web.Data, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, GradeLevel.Grade9,
            title: "Geometry 9", hour: 10);
        sara = await Seed.StudentAsync(web.Data, "Sara Ali", GradeLevel.Grade7);
        omar = await Seed.StudentAsync(web.Data, "Omar Ali", GradeLevel.Grade9);
        parent = await Seed.ParentAsync(web.Data, "Mona Ali", sara, omar);
    }

    public void Dispose() => web.Dispose();

    private Task<GroupDetailViewModel?> TeacherView(int groupId) =>
        web.Data.Service<ClassGroupService, GroupDetailViewModel?>(s => s.GetDetailAsync(teacher, groupId, "T"));

    [Fact]
    public async Task Parent_asks_to_join_for_a_child_and_the_teacher_sees_who_asked()
    {
        var browser = await web.SignInAsync("mona.ali");

        var catalog = await browser.GetStringAsync($"/Parent/FindClass?child={sara}");
        Assert.Contains("Algebra", catalog);
        Assert.DoesNotContain("Geometry 9", catalog);   // Sara is in Grade 7
        await PageSnapshot.SaveAsync(browser, $"/Parent/FindClass?child={sara}", "parent-findclass");

        var asked = await browser.PostFormAsync($"/Parent/Class?child={sara}&id={algebra}", $"/Parent/RequestToJoin?child={sara}&id={algebra}",
            new() { ["message"] = "Sara is keen on maths" });
        Assert.Equal(HttpStatusCode.Redirect, asked.StatusCode);

        var request = await web.Data.Db(db => db.BookingRequests.SingleAsync(r => r.StudentId == sara));
        Assert.Equal(parent, request.RequestedByUserId);
        var pending = Assert.Single((await TeacherView(algebra))!.PendingRequests);
        Assert.Equal("Sara Ali", pending.StudentName);
        Assert.Equal("Mona Ali", pending.RequestedByName);

        var classes = await browser.GetStringAsync($"/Parent/Classes?child={sara}");
        Assert.Contains("by you", classes);
        Assert.Contains("Waiting for the teacher", classes);

        var teacherBrowser = await web.SignInAsync("omar.hassan");
        Assert.Contains("by Mona Ali (parent)", await teacherBrowser.GetStringAsync($"/Teacher/Group/{algebra}"));
    }

    [Fact]
    public async Task Parent_can_withdraw_a_request_and_take_a_child_out_of_a_class()
    {
        await Classroom.JoinAsync(web.Data, omar, grade9);
        await web.Data.Service<Application.Students.StudentClassService, GroupResult>(s => s.RequestToJoinAsync(sara, algebra, null, sara));
        var requestId = await web.Data.Db(db => db.BookingRequests.Where(r => r.StudentId == sara).Select(r => r.Id).SingleAsync());
        var browser = await web.SignInAsync("mona.ali");

        Assert.Contains("by Sara", await browser.GetStringAsync($"/Parent/Classes?child={sara}"));
        await browser.PostFormAsync($"/Parent/Classes?child={sara}", $"/Parent/WithdrawRequest?child={sara}&id={requestId}", new());
        Assert.Empty((await TeacherView(algebra))!.PendingRequests);

        await browser.PostFormAsync($"/Parent/Classes?child={omar}", $"/Parent/LeaveClass?child={omar}&id={grade9}", new());
        var member = await web.Data.Db(db => db.ClassGroupMembers.SingleAsync(m => m.StudentId == omar));
        Assert.Equal(MemberStatus.Left, member.Status);
        Assert.Equal(parent, member.EndedByUserId);
        Assert.Equal(0, (await TeacherView(grade9))!.Members);
    }

    [Fact]
    public async Task Nothing_can_be_done_for_a_child_who_is_not_linked()
    {
        var stranger = await Seed.StudentAsync(web.Data, "Not Mine", GradeLevel.Grade7);
        var browser = await web.SignInAsync("mona.ali");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/Parent/Classes?child={stranger}")).StatusCode);
        var posted = await browser.PostFormAsync($"/Parent/Classes?child={sara}", $"/Parent/RequestToJoin?child={stranger}&id={algebra}", new());
        Assert.Equal(HttpStatusCode.NotFound, posted.StatusCode);
        Assert.Empty((await TeacherView(algebra))!.PendingRequests);

        // A class from another grade is not found for this child either.
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/Parent/Class?child={sara}&id={grade9}")).StatusCode);
    }
}
