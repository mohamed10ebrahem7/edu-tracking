using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class TeacherStudentsTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private Guid omar;
    private Guid nour;
    private Guid sara;
    private Guid ali;
    private int algebra;
    private int physics;
    private int math;

    public async Task InitializeAsync()
    {
        math = await Seed.SubjectAsync(app);
        var science = await Seed.SubjectAsync(app, "Science", "SCI");
        omar = await Seed.TeacherAsync(app, math, "Omar Hassan");
        nour = await Seed.TeacherAsync(app, science, "Nour Adel");
        sara = await Seed.StudentAsync(app, "Sara Ali");
        ali = await Seed.StudentAsync(app, "Ali Omar");

        algebra = await Seed.ClassAsync(app, omar, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        physics = await Seed.ClassAsync(app, nour, science, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Physics", hour: 12);
        await Classroom.JoinAsync(app, sara, algebra);
        await Classroom.JoinAsync(app, ali, algebra);
        await Classroom.JoinAsync(app, sara, physics);   // Sara also has another teacher
        await Classroom.ShiftIntoPastAsync(app, algebra, 2);
        await Classroom.ShiftIntoPastAsync(app, physics, 2);

        var mine = await Classroom.SessionIdsAsync(app, algebra);
        await Classroom.MarkAsync(app, mine[0], sara, AttendanceStatus.Present, 5, "Strong start");
        await Classroom.MarkAsync(app, mine[1], sara, AttendanceStatus.Absent);
        var theirs = await Classroom.SessionIdsAsync(app, physics);
        await Classroom.MarkAsync(app, theirs[0], sara, AttendanceStatus.Absent);
        await Classroom.MarkAsync(app, theirs[1], sara, AttendanceStatus.Absent);

        var myExam = await Classroom.ExamAsync(app, omar, math, "Midterm", DateTime.UtcNow.AddDays(-3), total: 40, pass: 20);
        await Classroom.MarkExamAsync(app, myExam, sara, 30, release: false);
        var theirExam = await Classroom.ExamAsync(app, nour, science, "Forces quiz", DateTime.UtcNow.AddDays(-3));
        await Classroom.MarkExamAsync(app, theirExam, sara, 10);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Figures_count_only_the_teachers_own_meetings_and_exams()
    {
        var list = await app.Service<TeacherStudentsService, TeacherStudentsViewModel>(s => s.ListAsync(omar, "T", null));

        Assert.Equal(["Ali Omar", "Sara Ali"], list.Students.Select(s => s.Name));
        var row = list.Students.Single(s => s.StudentId == sara);
        Assert.Equal(["Algebra"], row.CurrentClasses);
        Assert.Equal(2, row.Attendance.Marked);          // not Nour's two absences
        Assert.Equal(50m, row.Attendance.Rate);
        Assert.Equal(75.0m, row.ExamAveragePercent);      // own exam, even before release
        Assert.Equal(1, row.ExamsMarked);
    }

    [Fact]
    public async Task Detail_shows_classes_meetings_and_exams_for_this_teacher()
    {
        var detail = await app.Service<TeacherStudentsService, TeacherStudentDetailViewModel?>(s => s.GetAsync(omar, sara, "T"));

        Assert.Equal("Algebra", Assert.Single(detail!.Classes).Name);
        Assert.Equal(2, detail.RecentMeetings.Count);
        Assert.Equal("Strong start", detail.RecentMeetings.Last().Comment);
        var exam = Assert.Single(detail.Exams);
        Assert.Equal("Midterm", exam.Title);
        Assert.False(exam.Released);
        Assert.Equal("50%", detail.Stats.Single(s => s.Label == "Attendance").Value);
    }

    [Fact]
    public async Task Former_students_are_kept_and_strangers_are_not_found()
    {
        await app.Service<StudentClassService, GroupResult>(s => s.LeaveClassAsync(ali, algebra, ali));
        var stranger = await Seed.StudentAsync(app, "Nada Sami");

        var list = await app.Service<TeacherStudentsService, TeacherStudentsViewModel>(s => s.ListAsync(omar, "T", null));
        Assert.False(list.Students.Single(s => s.StudentId == ali).IsCurrent);
        Assert.Equal(1, list.CurrentCount);

        Assert.Null(await app.Service<TeacherStudentsService, TeacherStudentDetailViewModel?>(s => s.GetAsync(omar, stranger, "T")));
        Assert.Equal("Sara Ali", Assert.Single(
            (await app.Service<TeacherStudentsService, TeacherStudentsViewModel>(s => s.ListAsync(omar, "T", "sara"))).Students).Name);
    }
}
