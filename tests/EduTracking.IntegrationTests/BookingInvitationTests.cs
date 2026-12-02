using EduTracking.Application.Booking;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class BookingInvitationTests : IDisposable
{
    private static readonly WallClock Cairo = new(Seed.Zone);
    private readonly WebApp web = new();
    private Guid teacher;
    private Guid sara;
    private Guid ali;
    private int math;

    public BookingInvitationTests()
    {
        math = Seed.SubjectAsync(web.Data).GetAwaiter().GetResult();
        teacher = Seed.TeacherAsync(web.Data, math, "Omar Hassan", t => t.HourlyRate = 120).GetAwaiter().GetResult();
        sara = Seed.StudentAsync(web.Data, "Sara Ali").GetAwaiter().GetResult();
        ali = Seed.StudentAsync(web.Data, "Ali Omar", GradeLevel.Grade9).GetAwaiter().GetResult();
    }

    public void Dispose() => web.Dispose();

    private static DateTime At(int hour) => Cairo.ToUtc(Seed.Tomorrow(), new TimeOnly(hour, 0));

    private Task<BookingResult> Book(params string[] invites) =>
        web.Data.Service<PrivateBookingService, BookingResult>(s =>
            s.BookAsync(new BookingCommand(teacher, At(15), math, [sara], sara, null) { InviteUserNames = invites }));

    private Task<MyClassesViewModel?> Mine(Guid who) =>
        web.Data.Service<StudentClassService, MyClassesViewModel?>(s => s.GetMyClassesAsync(who));

    private Task<GroupDetailViewModel?> TeacherView(int groupId) =>
        web.Data.Service<ClassGroupService, GroupDetailViewModel?>(s => s.GetDetailAsync(teacher, groupId, "T"));

    private async Task<bool> IsFree()
    {
        var view = await web.Data.Service<PrivateBookingService, TeacherSlotsView?>(s => s.GetSlotsAsync(teacher, Cairo, Seed.Tomorrow()));
        return view!.Days.SelectMany(d => d.Slots).Any(s => s.StartUtc == At(15));
    }

    [Fact]
    public async Task Invited_friends_join_only_after_accepting()
    {
        var result = await Book("ALI.OMAR");

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(240m, result.Total);   // 120 per student, two students
        Assert.Contains("friend has been invited", result.Notice);
        Assert.Equal("Sara Ali", Assert.Single((await TeacherView(result.GroupId))!.PendingRequests).StudentName);

        var invitation = Assert.Single((await Mine(ali))!.Invitations);
        Assert.Equal("Sara Ali", invitation.InvitedBy);
        Assert.Equal(120m, invitation.PricePerStudent);
        Assert.Empty((await Mine(ali))!.Requests);

        var accepted = await web.Data.Service<PrivateBookingService, GroupResult>(s => s.AcceptInvitationAsync(ali, invitation.RequestId));
        Assert.True(accepted.Succeeded, accepted.Error);
        Assert.Equal(2, (await TeacherView(result.GroupId))!.PendingRequests.Count);

        foreach (var request in (await TeacherView(result.GroupId))!.PendingRequests)
        {
            Assert.True((await web.Data.Service<ClassGroupService, GroupResult>(s => s.ApproveRequestAsync(teacher, request.Id, teacher))).Succeeded);
        }
        Assert.Equal(2, (await TeacherView(result.GroupId))!.Members);
    }

    [Fact]
    public async Task With_auto_approve_an_accepted_invitation_is_confirmed_at_once()
    {
        await web.Data.Db(async db =>
        {
            (await db.Teachers.SingleAsync(t => t.UserId == teacher)).AutoApproveBookings = true;
            return await db.SaveChangesAsync();
        });
        var result = await Book("ali.omar");
        var invitation = (await Mine(ali))!.Invitations.Single();

        var accepted = await web.Data.Service<PrivateBookingService, GroupResult>(s => s.AcceptInvitationAsync(ali, invitation.RequestId));

        Assert.Equal("Accepted. You are in the session.", accepted.Notice);
        Assert.Equal(2, (await TeacherView(result.GroupId))!.Members);
    }

    [Fact]
    public async Task The_slot_is_freed_only_when_nobody_is_left()
    {
        await Book("ali.omar");
        var saraRequest = (await Mine(sara))!.Requests.Single().Id;
        var invitation = (await Mine(ali))!.Invitations.Single();

        await web.Data.Service<StudentClassService, GroupResult>(s => s.WithdrawRequestAsync(sara, saraRequest, sara));
        Assert.False(await IsFree());   // Ali's invitation is still open

        await web.Data.Service<PrivateBookingService, GroupResult>(s => s.DeclineInvitationAsync(ali, invitation.RequestId));
        Assert.True(await IsFree());
        Assert.Empty((await Mine(ali))!.Invitations);
    }

    [Fact]
    public async Task Bad_invitations_are_refused_and_nothing_is_booked()
    {
        Assert.Contains("No student uses the username \"nobody\"", (await Book("nobody")).Error);
        Assert.Equal("You are already in the session; invite other students.", (await Book("sara.ali")).Error);
        Assert.Contains("at most 5", (await Book("a", "b", "c", "d", "e", "f")).Error);

        Assert.True(await IsFree());
        Assert.Equal(0, await web.Data.Db(db => db.ClassGroups.CountAsync()));
    }

    [Fact]
    public async Task Invited_student_answers_from_the_portal()
    {
        var saraBrowser = await web.SignInAsync("sara.ali");
        var start = At(15).ToString("yyyy-MM-ddTHH:mm:ssZ");
        await saraBrowser.PostFormAsync($"/Student/Book?teacher={teacher}&start={start}", "/Student/Book", new()
        {
            ["teacher"] = teacher.ToString(), ["start"] = start, ["subjectId"] = math.ToString(), ["inviteUserNames"] = "ali.omar"
        });

        var aliBrowser = await web.SignInAsync("ali.omar");
        Assert.Contains("You have 1 invitation to a private session", await aliBrowser.GetStringAsync("/Student"));
        var mine = await aliBrowser.GetStringAsync("/Student/MyClasses");
        Assert.Contains("Sara Ali invited you to Private Mathematics with Omar Hassan", mine);
        await PageSnapshot.SaveAsync(aliBrowser, "/Student/MyClasses", "student-invitation");

        var requestId = (await Mine(ali))!.Invitations.Single().RequestId;
        await aliBrowser.PostFormAsync("/Student/MyClasses", $"/Student/AcceptInvitation/{requestId}", new());
        Assert.Contains("Accepted. The teacher confirms your place soon", await aliBrowser.GetStringAsync("/Student/MyClasses"));
    }
}
