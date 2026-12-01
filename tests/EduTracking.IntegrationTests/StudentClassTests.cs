using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class StudentClassTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private int math;
    private Guid teacher;
    private Guid student;

    public async Task InitializeAsync()
    {
        math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        student = await Seed.StudentAsync(app, "Sara Ali", GradeLevel.Grade7);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<ClassCatalogViewModel?> Catalog(ClassCatalogFilter? filter = null) =>
        app.Service<StudentClassService, ClassCatalogViewModel?>(s => s.GetCatalogAsync(student, filter ?? new()));

    private Task<GroupResult> Request(int groupId, string? message = null, Guid? who = null) =>
        app.Service<StudentClassService, GroupResult>(s => s.RequestToJoinAsync(who ?? student, groupId, message, who ?? student));

    private Task<GroupDetailViewModel?> TeacherView(int groupId) =>
        app.Service<ClassGroupService, GroupDetailViewModel?>(s => s.GetDetailAsync(teacher, groupId, "Teacher"));

    private int nextHour = 9;

    /// <summary>Each class gets its own hour: the teacher's service rightly refuses overlaps.</summary>
    private Task<int> NewClass(GradeLevel grade = GradeLevel.Grade7, int max = 5, string? title = null, bool open = true) =>
        Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, grade, max,
            title: title, open: open, hour: nextHour++);

    [Fact]
    public async Task Catalog_lists_open_classes_for_the_students_grade_only()
    {
        var mine = await NewClass(title: "Algebra basics");
        await NewClass(GradeLevel.Grade9, title: "Grade 9 class");

        var catalog = await Catalog();

        var row = Assert.Single(catalog!.Classes);
        Assert.Equal(mine, row.Id);
        Assert.Equal("Algebra basics", row.Name);
        Assert.Equal("Omar Hassan", row.Teacher);
        Assert.Equal(JoinState.CanRequest, row.State);
        Assert.Equal(4, row.UpcomingMeetings);
        Assert.Equal($"{Seed.Tomorrow().DayOfWeek} 09:00 - 10:00", Assert.Single(row.WeeklyPattern));
    }

    [Fact]
    public async Task Catalog_filters_by_subject_and_search()
    {
        var science = await Seed.SubjectAsync(app, "Science", "SCI");
        var scienceTeacher = await Seed.TeacherAsync(app, science, "Nour Adel");
        await Seed.ClassAsync(app, scienceTeacher, science, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek);
        await NewClass(title: "Algebra basics");

        Assert.Equal("Science", Assert.Single((await Catalog(new() { SubjectId = science }))!.Classes).Subject);
        Assert.Equal("Algebra basics", Assert.Single((await Catalog(new() { Search = "Algebra" }))!.Classes).Name);
        Assert.Equal("Nour Adel", Assert.Single((await Catalog(new() { Search = "Nour" }))!.Classes).Teacher);
        Assert.Equal(2, (await Catalog())!.Subjects.Count);
    }

    [Fact]
    public async Task Classes_of_deactivated_teachers_are_hidden()
    {
        await NewClass();
        await app.Db(async db =>
        {
            (await db.Users.SingleAsync(u => u.Id == teacher)).IsActive = false;
            return await db.SaveChangesAsync();
        });

        Assert.Empty((await Catalog())!.Classes);
    }

    [Fact]
    public async Task Request_is_pending_and_shows_on_the_teachers_class_page()
    {
        var groupId = await NewClass();

        var result = await Request(groupId, "  I missed the first unit.  ");

        Assert.True(result.Succeeded, result.Error);
        Assert.Contains("Request sent", result.Notice);
        var pending = Assert.Single((await TeacherView(groupId))!.PendingRequests);
        Assert.Equal("Sara Ali", pending.StudentName);
        Assert.Equal("I missed the first unit.", pending.Message);
        Assert.Equal(JoinState.Pending, Assert.Single((await Catalog())!.Classes).State);

        // A pending request does not hold a place.
        Assert.Equal(0, (await TeacherView(groupId))!.Members);
    }

    [Fact]
    public async Task Teacher_approval_makes_the_student_a_member()
    {
        var groupId = await NewClass();
        await Request(groupId);
        var requestId = (await TeacherView(groupId))!.PendingRequests.Single().Id;

        var approved = await app.Service<ClassGroupService, GroupResult>(s => s.ApproveRequestAsync(teacher, requestId, teacher));

        Assert.True(approved.Succeeded, approved.Error);
        Assert.Equal(JoinState.Member, Assert.Single((await Catalog())!.Classes).State);
        var detail = await app.Service<StudentClassService, ClassDetailViewModel?>(s => s.GetClassAsync(student, groupId));
        Assert.Equal("You are already in this class.", detail!.BlockedReason);
    }

    [Fact]
    public async Task Auto_approving_teacher_lets_the_student_straight_in()
    {
        await app.Db(async db =>
        {
            (await db.Teachers.SingleAsync(t => t.UserId == teacher)).AutoApproveBookings = true;
            return await db.SaveChangesAsync();
        });
        var groupId = await NewClass();

        var result = await Request(groupId);

        Assert.Equal("You have joined the class.", result.Notice);
        var view = await TeacherView(groupId);
        Assert.Equal(1, view!.Members);
        Assert.Empty(view.PendingRequests);
        Assert.Equal("Sara Ali", Assert.Single(view.Roster).Name);
    }

    [Fact]
    public async Task Duplicate_request_is_refused()
    {
        var groupId = await NewClass();
        await Request(groupId);

        var again = await Request(groupId);

        Assert.False(again.Succeeded);
        Assert.Contains("already asked", again.Error);
        Assert.Single((await TeacherView(groupId))!.PendingRequests);
    }

    [Fact]
    public async Task Full_closed_and_other_grade_classes_cannot_be_requested()
    {
        var full = await NewClass(max: 1);
        var other = await Seed.StudentAsync(app, "Ali Omar", GradeLevel.Grade7);
        await app.Db(async db =>
        {
            db.ClassGroupMembers.Add(new ClassGroupMember { ClassGroupId = full, StudentId = other, JoinedAtUtc = DateTime.UtcNow });
            (await db.ClassGroups.SingleAsync(g => g.Id == full)).MembersCount = 1;
            return await db.SaveChangesAsync();
        });
        var closed = await NewClass(open: false, title: "Closed");
        var grade9 = await NewClass(GradeLevel.Grade9, title: "Grade 9");

        Assert.Equal("This class is full.", (await Request(full)).Error);
        Assert.Equal("This class is not taking new students right now.", (await Request(closed)).Error);
        Assert.Equal("That class is not available.", (await Request(grade9)).Error);
    }

    [Fact]
    public async Task Teachers_notice_period_is_respected()
    {
        await app.Db(async db =>
        {
            (await db.Teachers.SingleAsync(t => t.UserId == teacher)).MinBookingNoticeHours = 24 * 60;
            return await db.SaveChangesAsync();
        });
        var groupId = await NewClass();

        var result = await Request(groupId);

        Assert.False(result.Succeeded);
        Assert.Contains("too late to join", result.Error);
    }

    [Fact]
    public async Task Overlong_message_is_refused()
    {
        var groupId = await NewClass();
        var result = await Request(groupId, new string('x', StudentClassService.MaxMessageLength + 1));
        Assert.False(result.Succeeded);
    }
}
