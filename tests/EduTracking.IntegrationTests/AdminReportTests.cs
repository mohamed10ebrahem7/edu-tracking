using EduTracking.Application.Admin;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Identity;

namespace EduTracking.IntegrationTests;

public sealed class AdminReportTests : IDisposable
{
    private readonly WebApp web = new();
    private Guid admin;
    private Guid omar;
    private Guid nour;

    public AdminReportTests()
    {
        SetUp().GetAwaiter().GetResult();
    }

    /// <summary>
    /// Algebra (Omar, Grade 7): two past meetings. Sara present + late, Ali absent + excused; the
    /// second meeting has a report. Physics (Nour, Grade 9): one past meeting, Omar Ali absent, no
    /// report; one future meeting cancelled.
    /// </summary>
    private async Task SetUp()
    {
        admin = await Seed.UserAsync(web.Data, "Hala Admin", AppRoles.Admin);
        var math = await Seed.SubjectAsync(web.Data);
        var science = await Seed.SubjectAsync(web.Data, "Science", "SCI");
        omar = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        nour = await Seed.TeacherAsync(web.Data, science, "Nour Adel");
        var sara = await Seed.StudentAsync(web.Data, "Sara Ali");
        var ali = await Seed.StudentAsync(web.Data, "Ali Omar");
        var omarAli = await Seed.StudentAsync(web.Data, "Omar Ali", GradeLevel.Grade9);

        var algebra = await Seed.ClassAsync(web.Data, omar, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra", maxStudents: 4);
        var physics = await Seed.ClassAsync(web.Data, nour, science, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, GradeLevel.Grade9,
            title: "Physics", maxStudents: 1, hour: 10);
        await Classroom.JoinAsync(web.Data, sara, algebra);
        await Classroom.JoinAsync(web.Data, ali, algebra);
        await Classroom.JoinAsync(web.Data, omarAli, physics);
        await Classroom.ShiftIntoPastAsync(web.Data, algebra, 2);
        await Classroom.ShiftIntoPastAsync(web.Data, physics, 1);

        var a = await Classroom.SessionIdsAsync(web.Data, algebra);
        await Attend(omar, a[0], (sara, AttendanceStatus.Present, 4), (ali, AttendanceStatus.Absent, null));
        await Attend(omar, a[1], (sara, AttendanceStatus.Late, 2), (ali, AttendanceStatus.Excused, null));
        await web.Data.Service<TeacherMeetingService, GroupResult>(s => s.SaveReportAsync(omar, a[1], "Equations", null));

        var p = await Classroom.SessionIdsAsync(web.Data, physics);
        await Attend(nour, p[0], (omarAli, AttendanceStatus.Absent, null));
        await web.Data.Service<TeacherMeetingService, GroupResult>(s => s.CancelAsync(nour, p[1], "Holiday"));

        var released = await Classroom.ExamAsync(web.Data, omar, math, "Midterm", DateTime.UtcNow.AddDays(-3), total: 40, pass: 20);
        await Classroom.MarkExamAsync(web.Data, released, sara, 30);
        await Classroom.MarkExamAsync(web.Data, released, ali, 10);
        var hidden = await Classroom.ExamAsync(web.Data, omar, math, "Quiz", DateTime.UtcNow.AddDays(-2), total: 10, pass: 5);
        await Classroom.MarkExamAsync(web.Data, hidden, sara, 1, release: false);
    }

    public void Dispose() => web.Dispose();

    private Task<GroupResult> Attend(Guid teacher, long session, params (Guid Student, AttendanceStatus Status, byte? Rating)[] rows) =>
        web.Data.Service<TeacherMeetingService, GroupResult>(s => s.SaveAttendanceAsync(teacher, session,
            [.. rows.Select(r => new AttendanceInput { StudentId = r.Student, Attendance = r.Status, Rating = r.Rating })]));

    private Task<AdminReportViewModel> Report(DateOnly? from = null, DateOnly? to = null) =>
        web.Data.Service<AdminReportService, AdminReportViewModel>(s => s.GetAsync(admin, "admin", from, to));

    private static string Stat(AdminReportViewModel r, string label) => r.Stats.Single(s => s.Label == label).Value;

    [Fact]
    public async Task Attendance_is_broken_down_by_subject_grade_and_teacher()
    {
        var r = await Report();

        Assert.Equal("50%", Stat(r, "Attendance"));             // 2 attended of 4; the excused one is left out
        var maths = r.BySubject.Single(s => s.Subject == "Mathematics");
        Assert.Equal(67m, maths.Rate);
        Assert.Equal(3.0m, maths.AverageRating);
        Assert.Equal(0m, r.BySubject.Single(s => s.Subject == "Science").Rate);
        Assert.Equal(["Grade 7", "Grade 9"], r.ByGrade.Select(g => g.Subject));
        Assert.Equal("1", Stat(r, "Active students"));
    }

    [Fact]
    public async Task Teachers_write_up_rate_counts_meetings_with_attendance_and_a_report()
    {
        var r = await Report();

        var omarRow = r.ByTeacher.Single(t => t.TeacherId == omar);
        Assert.Equal((2, 1, 50m), (omarRow.MeetingsHeld, omarRow.WrittenUp, omarRow.WriteUpRate!.Value));
        var nourRow = r.ByTeacher.Single(t => t.TeacherId == nour);
        Assert.Equal((1, 0), (nourRow.MeetingsHeld, nourRow.WrittenUp));
        Assert.Equal("3", Stat(r, "Meetings held"));
        Assert.Equal("33%", Stat(r, "Written up"));
    }

    [Fact]
    public async Task Exam_figures_use_released_results_only()
    {
        var r = await Report();

        var maths = Assert.Single(r.Exams);
        Assert.Equal((2, 2), (maths.Exams, maths.Marked));      // the unreleased quiz counts as an exam, not its mark
        Assert.Equal(50.0m, maths.AveragePercent);
        Assert.Equal(50m, maths.PassRate);
        Assert.Equal("50.0%", Stat(r, "Exam average"));
    }

    [Fact]
    public async Task Cancellations_and_class_fill()
    {
        var r = await Report(to: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10));

        Assert.Equal("1 cancelled", r.Stats.Single(s => s.Label == "Meetings held").Trend);
        Assert.Equal(["Physics", "Algebra"], r.ClassFill.Select(c => c.Name));
        Assert.Equal(100m, r.ClassFill[0].FillPercent);
        Assert.Equal(50m, r.ClassFill[1].FillPercent);
    }

    [Fact]
    public async Task Date_range_is_respected_and_corrected()
    {
        var old = await Report(new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 31));
        Assert.Empty(old.BySubject);
        Assert.Equal("—", Stat(old, "Attendance"));

        var swapped = await Report(new DateOnly(2020, 1, 31), new DateOnly(2020, 1, 1));
        Assert.Equal(new DateOnly(2020, 1, 1), swapped.From);
        Assert.Contains("swapped", swapped.Notice);

        var tooLong = await Report(new DateOnly(2018, 1, 1), new DateOnly(2020, 1, 1));
        Assert.Equal(AdminReportViewModel.MaxDays, tooLong.To.DayNumber - tooLong.From.DayNumber + 1);
        Assert.Contains("at most", tooLong.Notice);
    }

    [Fact]
    public async Task Reports_page_renders()
    {
        var browser = await web.SignInAsync("hala.admin");
        var html = await browser.GetStringAsync("/Admin/Reports");

        Assert.Contains("Attendance by subject", html);
        Assert.Contains("Omar Hassan", html);
        Assert.Contains("to finish", html);
        await PageSnapshot.SaveAsync(browser, "/Admin/Reports", "admin-reports");
    }
}
