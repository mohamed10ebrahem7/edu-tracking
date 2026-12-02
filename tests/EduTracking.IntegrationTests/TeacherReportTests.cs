using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class TeacherReportTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private Guid teacher;
    private Guid student;
    private List<long> sessions = [];

    public async Task InitializeAsync()
    {
        var math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        student = await Seed.StudentAsync(app, "Sara Ali");
        var groupId = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        await Classroom.JoinAsync(app, student, groupId);
        await Classroom.ShiftIntoPastAsync(app, groupId, 2);
        sessions = await Classroom.SessionIdsAsync(app, groupId);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<GroupResult> Save(long id, string? topics, string? homework = null, Guid? who = null) =>
        app.Service<TeacherMeetingService, GroupResult>(s => s.SaveReportAsync(who ?? teacher, id, topics, homework));

    [Fact]
    public async Task Report_is_saved_updated_and_read_by_the_class()
    {
        Assert.True((await Save(sessions[1], "Linear equations", "Page 42")).Succeeded);
        var updated = await Save(sessions[1], "  Linear equations and word problems  ", "   ");

        Assert.True(updated.Succeeded, updated.Error);
        Assert.Equal(1, await app.Db(db => db.SessionReports.CountAsync(r => r.SessionId == sessions[1])));

        var meeting = await app.Service<TeacherMeetingService, MeetingViewModel?>(s => s.GetAsync(teacher, sessions[1], "T"));
        Assert.Equal("Linear equations and word problems", meeting!.TopicsCovered);
        Assert.Null(meeting.Homework);

        var history = await app.Service<StudentScheduleService, StudentHistoryViewModel?>(s => s.GetHistoryAsync(student, 1));
        Assert.Equal("Linear equations and word problems", history!.Entries.Single(e => e.Meeting.SessionId == sessions[1]).TopicsCovered);
    }

    [Fact]
    public async Task Report_rules()
    {
        Assert.Equal("Write what the meeting covered.", (await Save(sessions[1], " ")).Error);
        Assert.Equal("The report can be written once the meeting has started.", (await Save(sessions[2], "Too early")).Error);
        Assert.False((await Save(sessions[1], new string('x', TeacherMeetingService.MaxTopicsLength + 1))).Succeeded);

        var other = await Seed.TeacherAsync(app, await Seed.SubjectAsync(app, "Science", "SCI"), "Nour Adel");
        Assert.Equal("That meeting no longer exists.", (await Save(sessions[1], "Not mine", who: other)).Error);
    }
}
