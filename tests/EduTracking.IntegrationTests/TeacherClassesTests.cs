using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class TeacherClassesTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private int math;
    private Guid teacher;
    private Guid student;

    public async Task InitializeAsync()
    {
        math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        student = await Seed.StudentAsync(app, "Sara Ali");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<TeacherClassesViewModel> Page(Guid? who = null) =>
        app.Service<TeacherClassesService, TeacherClassesViewModel>(s => s.GetAsync(who ?? teacher, "T"));

    private Task<int> NewClass(string title, int hour, int weeks = 4) =>
        Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: title, hour: hour, weeks: weeks);

    [Fact]
    public async Task Lists_running_classes_with_requests_and_next_meeting()
    {
        var algebra = await NewClass("Algebra", 10);
        await Classroom.JoinAsync(app, student, algebra);
        var other = await Seed.StudentAsync(app, "Ali Omar");
        await app.Service<StudentClassService, GroupResult>(s => s.RequestToJoinAsync(other, algebra, null, other));

        var page = await Page();

        var row = Assert.Single(page.Current);
        Assert.Equal("Algebra", row.Name);
        Assert.Equal(1, row.Members);
        Assert.Equal(1, row.PendingRequests);
        Assert.Equal(4, row.MeetingsLeft);
        Assert.Equal(new DateTime(Seed.Tomorrow(), new TimeOnly(10, 0)), row.NextMeetingLocal);
        Assert.Equal("1", page.Stats.Single(s => s.Label == "Waiting to join").Value);
        Assert.Equal("1", page.Stats.Single(s => s.Label == "Students").Value);
    }

    [Fact]
    public async Task Needs_attention_tracks_missing_attendance_and_reports()
    {
        var algebra = await NewClass("Algebra", 10);
        await Classroom.JoinAsync(app, student, algebra);
        await Classroom.ShiftIntoPastAsync(app, algebra, 2);   // two past meetings
        var sessions = await Classroom.SessionIdsAsync(app, algebra);

        var page = await Page();
        Assert.Equal(2, page.NeedsAttention.Count);
        Assert.All(page.NeedsAttention, n => Assert.Equal("Attendance and report", n.Missing));
        Assert.Equal(sessions[1], page.NeedsAttention[0].SessionId);   // newest first

        await app.Service<TeacherMeetingService, GroupResult>(s =>
            s.SaveAttendanceAsync(teacher, sessions[1], [new AttendanceInput { StudentId = student, Attendance = AttendanceStatus.Present }]));
        Assert.Equal("Report", (await Page()).NeedsAttention.Single(n => n.SessionId == sessions[1]).Missing);

        await app.Service<TeacherMeetingService, GroupResult>(s => s.SaveReportAsync(teacher, sessions[1], "Equations", null));
        Assert.DoesNotContain((await Page()).NeedsAttention, n => n.SessionId == sessions[1]);
    }

    [Fact]
    public async Task Empty_and_cancelled_meetings_need_no_attention()
    {
        var empty = await NewClass("Nobody joined", 9);
        var algebra = await NewClass("Algebra", 11);
        await Classroom.JoinAsync(app, student, algebra);
        var first = (await Classroom.SessionIdsAsync(app, algebra))[0];
        await app.Service<TeacherMeetingService, GroupResult>(s => s.CancelAsync(teacher, first, "Holiday"));
        await Classroom.ShiftIntoPastAsync(app, empty, 1);
        await Classroom.ShiftIntoPastAsync(app, algebra, 1);

        Assert.Empty((await Page()).NeedsAttention);
    }

    [Fact]
    public async Task Finished_classes_are_listed_apart_and_other_teachers_see_nothing()
    {
        var old = await NewClass("Last term", 9, weeks: 2);
        await Classroom.ShiftIntoPastAsync(app, old, 10);
        await app.Db(async db =>
        {
            var group = await db.ClassGroups.SingleAsync(g => g.Id == old);
            group.StartDate = group.StartDate.AddDays(-70);
            group.EndDate = group.EndDate.AddDays(-70);
            return await db.SaveChangesAsync();
        });
        await NewClass("This term", 11);

        var page = await Page();
        Assert.Equal("This term", Assert.Single(page.Current).Name);
        Assert.Equal("Last term", Assert.Single(page.Finished).Name);

        var other = await Seed.TeacherAsync(app, math, "Nour Adel");
        var theirs = await Page(other);
        Assert.Empty(theirs.Current);
        Assert.Empty(theirs.Finished);
    }
}
