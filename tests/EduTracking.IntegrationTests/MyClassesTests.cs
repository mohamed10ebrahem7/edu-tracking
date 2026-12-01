using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class MyClassesTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private Guid teacher;
    private Guid student;
    private int groupId;

    public async Task InitializeAsync()
    {
        var math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        student = await Seed.StudentAsync(app, "Sara Ali");
        groupId = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, maxStudents: 1, title: "Algebra");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<MyClassesViewModel?> Mine(Guid? who = null) =>
        app.Service<StudentClassService, MyClassesViewModel?>(s => s.GetMyClassesAsync(who ?? student));

    private Task<GroupResult> Ask(Guid who) =>
        app.Service<StudentClassService, GroupResult>(s => s.RequestToJoinAsync(who, groupId, null, who));

    private Task<GroupDetailViewModel?> TeacherView() =>
        app.Service<ClassGroupService, GroupDetailViewModel?>(s => s.GetDetailAsync(teacher, groupId, "T"));

    private async Task<GroupResult> TeacherApproves()
    {
        var id = (await TeacherView())!.PendingRequests.Single().Id;
        return await app.Service<ClassGroupService, GroupResult>(s => s.ApproveRequestAsync(teacher, id, teacher));
    }

    [Fact]
    public async Task Approved_request_shows_as_a_current_class()
    {
        await Ask(student);
        Assert.Equal(1, (await Mine())!.PendingCount);

        await TeacherApproves();

        var mine = await Mine();
        var row = Assert.Single(mine!.Current);
        Assert.Equal("Algebra", row.Name);
        Assert.Equal(4, row.MeetingsLeft);
        Assert.Equal(BookingRequestStatus.Approved, Assert.Single(mine.Requests).Status);
        Assert.Equal(0, mine.PendingCount);
    }

    [Fact]
    public async Task Declined_request_carries_the_teachers_message()
    {
        await Ask(student);
        var id = (await TeacherView())!.PendingRequests.Single().Id;
        await app.Service<ClassGroupService, GroupResult>(s => s.DeclineRequestAsync(teacher, id, "Try the Grade 7 review class", teacher));

        var request = Assert.Single((await Mine())!.Requests);

        Assert.Equal(BookingRequestStatus.Declined, request.Status);
        Assert.Equal("Try the Grade 7 review class", request.TeacherMessage);
        Assert.False(request.CanWithdraw);
    }

    [Fact]
    public async Task Withdrawn_request_leaves_the_teachers_inbox_and_can_be_made_again()
    {
        await Ask(student);
        var id = (await Mine())!.Requests.Single().Id;

        var withdrawn = await app.Service<StudentClassService, GroupResult>(s => s.WithdrawRequestAsync(student, id, student));

        Assert.True(withdrawn.Succeeded, withdrawn.Error);
        Assert.Empty((await TeacherView())!.PendingRequests);
        Assert.Equal(BookingRequestStatus.WithdrawnByStudent, (await Mine())!.Requests.Single().Status);
        Assert.True((await Ask(student)).Succeeded);
    }

    [Fact]
    public async Task Students_cannot_withdraw_someone_elses_or_an_answered_request()
    {
        await Ask(student);
        var id = (await Mine())!.Requests.Single().Id;
        var other = await Seed.StudentAsync(app, "Ali Omar");

        Assert.False((await app.Service<StudentClassService, GroupResult>(s => s.WithdrawRequestAsync(other, id, other))).Succeeded);

        await TeacherApproves();
        var late = await app.Service<StudentClassService, GroupResult>(s => s.WithdrawRequestAsync(student, id, student));
        Assert.Equal("The teacher has already answered that request.", late.Error);
    }

    [Fact]
    public async Task Leaving_frees_the_place_for_someone_else()
    {
        await Ask(student);
        await TeacherApproves();
        Assert.True((await TeacherView())!.IsFull);

        var left = await app.Service<StudentClassService, GroupResult>(s => s.LeaveClassAsync(student, groupId, student));

        Assert.True(left.Succeeded, left.Error);
        var view = await TeacherView();
        Assert.Equal(0, view!.Members);
        Assert.Equal(MemberStatus.Left, Assert.Single(view.Roster).Status);

        var mine = await Mine();
        Assert.Empty(mine!.Current);
        Assert.Equal("You left", Assert.Single(mine.Past).PastLabel);

        // The freed place can be taken by another student.
        var other = await Seed.StudentAsync(app, "Ali Omar");
        await Ask(other);
        Assert.True((await TeacherApproves()).Succeeded);
    }

    [Fact]
    public async Task Leaving_twice_or_a_class_you_are_not_in_is_refused()
    {
        Assert.False((await app.Service<StudentClassService, GroupResult>(s => s.LeaveClassAsync(student, groupId, student))).Succeeded);

        await Ask(student);
        await TeacherApproves();
        await app.Service<StudentClassService, GroupResult>(s => s.LeaveClassAsync(student, groupId, student));

        Assert.Equal("You are not in that class.",
            (await app.Service<StudentClassService, GroupResult>(s => s.LeaveClassAsync(student, groupId, student))).Error);
        Assert.Equal(0, (await TeacherView())!.Members);
    }

    [Fact]
    public async Task Removal_by_the_teacher_shows_in_past_classes()
    {
        await Ask(student);
        await TeacherApproves();
        await app.Service<ClassGroupService, GroupResult>(s => s.RemoveMemberAsync(teacher, groupId, student, teacher));

        Assert.Equal("Removed by the teacher", Assert.Single((await Mine())!.Past).PastLabel);
    }
}
