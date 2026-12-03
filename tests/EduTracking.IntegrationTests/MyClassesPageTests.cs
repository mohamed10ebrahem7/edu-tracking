using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.IntegrationTests;

public sealed class MyClassesPageTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Student_sees_classes_and_requests_and_can_withdraw_and_leave()
    {
        var math = await Seed.SubjectAsync(web.Data);
        var science = await Seed.SubjectAsync(web.Data, "Science", "SCI");
        var teacher = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        await web.Data.Db(db => { db.TeacherSubjects.Add(new() { TeacherId = teacher, SubjectId = science }); return db.SaveChangesAsync(); });
        var day = Seed.Tomorrow();
        var algebra = await Seed.ClassAsync(web.Data, teacher, math, day, day.DayOfWeek, title: "Algebra", hour: 10);
        var physics = await Seed.ClassAsync(web.Data, teacher, science, day, day.DayOfWeek, title: "Physics", hour: 12);
        var student = await Seed.StudentAsync(web.Data, "Sara Ali");

        // Joined Algebra (approved by the teacher); asked to join Physics (pending).
        await web.Data.Send(new RequestToJoinCommand(student, algebra, null, student));
        await web.Data.Send(new RequestToJoinCommand(student, physics, "Please", student));
        await web.Data.Run(async sp =>
        {
            var sender = sp.GetRequiredService<ISender>();
            var detail = await sender.Send(new GetClassGroupDetailQuery(teacher, algebra, "T"));
            await sender.Send(new ApproveJoinRequestCommand(teacher, detail!.PendingRequests.Single().Id, teacher));
        });

        var browser = await web.SignInAsync("sara.ali");
        var html = await browser.GetStringAsync("/Student/MyClasses");
        Assert.Contains("Current classes (1)", html);
        Assert.Contains("Waiting for the teacher", html);
        Assert.Contains("Approved", html);
        await PageSnapshot.SaveAsync(browser, "/Student/MyClasses", "student-myclasses");

        var pendingId = (await web.Data.Send(new GetMyClassesQuery(student)))!
            .Requests.Single(r => r.CanWithdraw).Id;
        await browser.PostFormAsync("/Student/MyClasses", $"/Student/WithdrawRequest/{pendingId}", new());
        await browser.PostFormAsync("/Student/MyClasses", $"/Student/LeaveClass/{algebra}", new());

        html = await browser.GetStringAsync("/Student/MyClasses");
        Assert.Contains("Current classes (0)", html);
        Assert.Contains("Withdrawn", html);
        Assert.Contains("You left", html);
    }
}
