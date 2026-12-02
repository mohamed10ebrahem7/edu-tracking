using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class TeacherAttendanceTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private Guid teacher;
    private Guid sara;
    private Guid ali;
    private int groupId;
    private List<long> sessions = [];

    public async Task InitializeAsync()
    {
        var math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        sara = await Seed.StudentAsync(app, "Sara Ali");
        ali = await Seed.StudentAsync(app, "Ali Omar");
        groupId = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        await Classroom.JoinAsync(app, sara, groupId);
        await Classroom.JoinAsync(app, ali, groupId);
        await Classroom.ShiftIntoPastAsync(app, groupId, 2);   // meetings 0 and 1 are past
        sessions = await Classroom.SessionIdsAsync(app, groupId);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<GroupResult> Save(long id, params AttendanceInput[] rows) =>
        app.Service<TeacherMeetingService, GroupResult>(s => s.SaveAttendanceAsync(teacher, id, rows));

    private Task<MeetingViewModel?> Meeting(long id) =>
        app.Service<TeacherMeetingService, MeetingViewModel?>(s => s.GetAsync(teacher, id, "T"));

    private static AttendanceInput Row(Guid student, AttendanceStatus status, byte? rating = null, int? minutes = null, string? comment = null) =>
        new() { StudentId = student, Attendance = status, Rating = rating, MinutesAttended = minutes, Comment = comment };

    [Fact]
    public async Task Marking_everyone_completes_the_meeting_and_reaches_the_student()
    {
        var saved = await Save(sessions[1],
            Row(sara, AttendanceStatus.Present, 5, 60, "  Excellent questions  "),
            Row(ali, AttendanceStatus.Absent, 4, 30, "Missed it"));

        Assert.True(saved.Succeeded, saved.Error);
        Assert.Contains("complete", saved.Notice);

        var meeting = await Meeting(sessions[1]);
        Assert.Equal(SessionStatus.Completed, meeting!.Status);
        Assert.Equal("Completed", meeting.Badge.Label);
        Assert.Equal(2, meeting.MarkedCount);

        // Absent students keep the comment but get no minutes or rating.
        var absent = meeting.Roster.Single(r => r.StudentId == ali);
        Assert.Null(absent.Rating);
        Assert.Null(absent.MinutesAttended);
        Assert.Equal("Missed it", absent.Comment);

        var seats = await app.Db(db => db.Sessions.Where(s => s.Id == sessions[1]).Select(s => s.SeatsTaken).SingleAsync());
        Assert.Equal(2, seats);

        var history = await app.Service<StudentScheduleService, StudentHistoryViewModel?>(s => s.GetHistoryAsync(sara, 1));
        var entry = history!.Entries.Single(e => e.Meeting.SessionId == sessions[1]);
        Assert.Equal("Present", entry.Meeting.Badge.Label);
        Assert.Equal((byte)5, entry.Rating);
        Assert.Equal("Excellent questions", entry.TeacherComment);

        var report = await app.Service<StudentReportService, StudentReportViewModel?>(s => s.GetAsync(ali));
        Assert.Equal(0m, report!.Overall.Rate);
    }

    [Fact]
    public async Task Partly_marked_meeting_is_not_complete_until_everyone_is_marked()
    {
        await Save(sessions[0], Row(sara, AttendanceStatus.Late, 3));

        var meeting = await Meeting(sessions[0]);
        Assert.Equal(SessionStatus.Scheduled, meeting!.Status);
        Assert.Equal("Partly marked", meeting.Badge.Label);

        await Save(sessions[0], Row(ali, AttendanceStatus.Excused));
        Assert.Equal(SessionStatus.Completed, (await Meeting(sessions[0]))!.Status);
    }

    [Fact]
    public async Task Attendance_can_be_corrected_later_without_duplicates()
    {
        await Save(sessions[1], Row(sara, AttendanceStatus.Absent), Row(ali, AttendanceStatus.Present));

        await Save(sessions[1], Row(sara, AttendanceStatus.Present, 4, 55, "Arrived after all"));

        var rows = await app.Db(db => db.SessionParticipants.Where(p => p.SessionId == sessions[1]).ToListAsync());
        Assert.Equal(2, rows.Count);
        var fixedRow = rows.Single(r => r.StudentId == sara);
        Assert.Equal(AttendanceStatus.Present, fixedRow.Attendance);
        Assert.Equal((byte)4, fixedRow.PerformanceRating);
        Assert.Equal(55, fixedRow.MinutesAttended);
    }

    [Fact]
    public async Task Not_marked_rows_are_skipped()
    {
        await Save(sessions[1], Row(sara, AttendanceStatus.Present), Row(ali, AttendanceStatus.NotMarked));

        var meeting = await Meeting(sessions[1]);
        Assert.Equal(1, meeting!.MarkedCount);
        Assert.False(meeting.Roster.Single(r => r.StudentId == ali).IsMarked);
    }

    [Fact]
    public async Task Invalid_input_is_refused_and_nothing_is_saved()
    {
        var outsider = await Seed.StudentAsync(app, "Nada Sami");

        Assert.Equal("One of the students is not in this meeting.", (await Save(sessions[1], Row(outsider, AttendanceStatus.Present))).Error);
        Assert.Equal("Ratings go from 1 to 5.", (await Save(sessions[1], Row(sara, AttendanceStatus.Present, rating: 6))).Error);
        Assert.Equal("Minutes attended must be between 0 and 60.", (await Save(sessions[1], Row(sara, AttendanceStatus.Present, minutes: 90))).Error);

        Assert.Equal(0, (await Meeting(sessions[1]))!.MarkedCount);
    }

    [Fact]
    public async Task Future_cancelled_and_other_teachers_meetings_cannot_be_marked()
    {
        Assert.Equal("Attendance can be taken once the meeting has started.",
            (await Save(sessions[2], Row(sara, AttendanceStatus.Present))).Error);

        await app.Service<TeacherMeetingService, GroupResult>(s => s.CancelAsync(teacher, sessions[3], "Holiday"));
        Assert.Equal("This meeting was cancelled.", (await Save(sessions[3], Row(sara, AttendanceStatus.Present))).Error);

        var other = await Seed.TeacherAsync(app, await Seed.SubjectAsync(app, "Science", "SCI"), "Nour Adel");
        var result = await app.Service<TeacherMeetingService, GroupResult>(
            s => s.SaveAttendanceAsync(other, sessions[1], [Row(sara, AttendanceStatus.Present)]));
        Assert.Equal("That meeting no longer exists.", result.Error);
    }
}
