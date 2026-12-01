using EduTracking.Application.Students;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class StudentReportTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private int math;
    private Guid teacher;
    private Guid student;
    private int groupId;

    public async Task InitializeAsync()
    {
        math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        student = await Seed.StudentAsync(app, "Sara Ali");
        groupId = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, weeks: 8, title: "Algebra");
        await Classroom.JoinAsync(app, student, groupId);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<StudentReportViewModel?> Report(Guid? who = null) =>
        app.Service<StudentReportService, StudentReportViewModel?>(s => s.GetAsync(who ?? student));

    [Fact]
    public async Task Only_marked_results_of_published_exams_are_shown()
    {
        var midterm = await Classroom.ExamAsync(app, teacher, math, "Midterm", DateTime.UtcNow.AddDays(-10), total: 40, pass: 20);
        var draft = await Classroom.ExamAsync(app, teacher, math, "Draft quiz", DateTime.UtcNow.AddDays(-5), published: false);
        var unmarked = await Classroom.ExamAsync(app, teacher, math, "Unmarked", DateTime.UtcNow.AddDays(-2));
        await Classroom.MarkExamAsync(app, midterm, student, 34, "A", "Excellent work");
        await Classroom.MarkExamAsync(app, draft, student, 90);
        await Classroom.MarkExamAsync(app, unmarked, student, null);

        var report = await Report();

        var result = Assert.Single(report!.Results);
        Assert.Equal("Midterm", result.Title);
        Assert.Equal(85m, result.Percent);
        Assert.True(result.Passed);
        Assert.Equal("Excellent work", result.Feedback);
        Assert.Equal("85.0%", report.Stats.Single(s => s.Label == "Average exam score").Value);
        Assert.Equal("1/1", report.Stats.Single(s => s.Label == "Exams passed").Value);
    }

    [Fact]
    public async Task Failing_score_is_reported_as_not_passed()
    {
        var quiz = await Classroom.ExamAsync(app, teacher, math, "Quiz", DateTime.UtcNow.AddDays(-3), total: 20, pass: 10);
        await Classroom.MarkExamAsync(app, quiz, student, 8);

        var result = Assert.Single((await Report())!.Results);

        Assert.False(result.Passed);
        Assert.Equal(40m, result.Percent);
    }

    [Fact]
    public async Task Attendance_counts_late_as_attended_and_ignores_excused_absences()
    {
        await Classroom.ShiftIntoPastAsync(app, groupId, 6);
        var sessions = await Classroom.SessionIdsAsync(app, groupId);
        await Classroom.MarkAsync(app, sessions[0], student, AttendanceStatus.Present, 5);
        await Classroom.MarkAsync(app, sessions[1], student, AttendanceStatus.Present, 4);
        await Classroom.MarkAsync(app, sessions[2], student, AttendanceStatus.Late, 3);
        await Classroom.MarkAsync(app, sessions[3], student, AttendanceStatus.Absent);
        await Classroom.MarkAsync(app, sessions[4], student, AttendanceStatus.Excused);

        var report = await Report();

        var maths = Assert.Single(report!.AttendanceBySubject);
        Assert.Equal((2, 1, 1, 1), (maths.Present, maths.Late, maths.Absent, maths.Excused));
        Assert.Equal(75m, maths.Rate);
        Assert.Equal(4.0m, maths.AverageRating);
        Assert.Equal("75%", report.Stats.Single(s => s.Label == "Attendance").Value);
        Assert.Equal("4.0 / 5", report.Stats.Single(s => s.Label == "Teacher rating").Value);
    }

    [Fact]
    public async Task Upcoming_exams_come_from_the_students_current_teachers_only()
    {
        var otherTeacher = await Seed.TeacherAsync(app, math, "Nour Adel");
        await Classroom.ExamAsync(app, teacher, math, "Final exam", DateTime.UtcNow.AddDays(14));
        await Classroom.ExamAsync(app, otherTeacher, math, "Other teacher's exam", DateTime.UtcNow.AddDays(14));
        await Classroom.ExamAsync(app, teacher, math, "Grade 9 exam", DateTime.UtcNow.AddDays(14), grade: GradeLevel.Grade9);
        await Classroom.ExamAsync(app, teacher, math, "Past exam", DateTime.UtcNow.AddDays(-14));

        Assert.Equal("Final exam", Assert.Single((await Report())!.UpcomingExams).Title);

        await app.Service<StudentClassService, EduTracking.Application.Teaching.GroupResult>(
            s => s.LeaveClassAsync(student, groupId, student));
        Assert.Empty((await Report())!.UpcomingExams);
    }

    [Fact]
    public async Task A_student_never_sees_another_students_marks()
    {
        var other = await Seed.StudentAsync(app, "Ali Omar");
        var exam = await Classroom.ExamAsync(app, teacher, math, "Midterm", DateTime.UtcNow.AddDays(-10));
        await Classroom.MarkExamAsync(app, exam, other, 99);
        await Classroom.ShiftIntoPastAsync(app, groupId, 2);
        await Classroom.MarkAsync(app, (await Classroom.SessionIdsAsync(app, groupId))[0], other, AttendanceStatus.Absent);

        var report = await Report();

        Assert.Empty(report!.Results);
        Assert.Empty(report.AttendanceBySubject);
        Assert.Equal("—", report.Stats.Single(s => s.Label == "Attendance").Value);
    }
}
