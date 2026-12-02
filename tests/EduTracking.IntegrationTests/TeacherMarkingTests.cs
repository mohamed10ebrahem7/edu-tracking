using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;

namespace EduTracking.IntegrationTests;

public sealed class TeacherMarkingTests : IAsyncLifetime
{
    private readonly TestApp app = new();
    private int math;
    private Guid teacher;
    private Guid sara;
    private Guid ali;
    private int examId;

    public async Task InitializeAsync()
    {
        math = await Seed.SubjectAsync(app);
        teacher = await Seed.TeacherAsync(app, math);
        sara = await Seed.StudentAsync(app, "Sara Ali");
        ali = await Seed.StudentAsync(app, "Ali Omar");
        var algebra = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        await Classroom.JoinAsync(app, sara, algebra);
        await Classroom.JoinAsync(app, ali, algebra);
        examId = await Classroom.ExamAsync(app, teacher, math, "Midterm", DateTime.UtcNow.AddDays(-1), total: 40, pass: 20);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task<GradebookViewModel?> Sheet(Guid? who = null) =>
        app.Service<TeacherExamService, GradebookViewModel?>(s => s.GetGradebookAsync(who ?? teacher, examId, "T"));

    private Task<GroupResult> Mark(params MarkInput[] rows) =>
        app.Service<TeacherExamService, GroupResult>(s => s.SaveMarksAsync(teacher, examId, rows));

    private Task<GroupResult> Release(bool release = true) =>
        app.Service<TeacherExamService, GroupResult>(s => s.SetResultsReleasedAsync(teacher, examId, release));

    private Task<StudentReportViewModel?> Report(Guid student) =>
        app.Service<StudentReportService, StudentReportViewModel?>(s => s.GetAsync(student));

    [Fact]
    public async Task Sheet_lists_the_teachers_students_for_the_subject_and_grade()
    {
        var sheet = await Sheet();

        Assert.Equal(["Ali Omar", "Sara Ali"], sheet!.Rows.Select(r => r.Name));
        Assert.True(sheet.CanMark);
        Assert.False(sheet.CanRelease);
        Assert.Null(await Sheet(await Seed.TeacherAsync(app, math, "Nour Adel")));
    }

    [Fact]
    public async Task Marks_stay_hidden_until_released_and_corrections_show_after()
    {
        var saved = await Mark(
            new MarkInput { StudentId = sara, Score = 34, LetterGrade = " a ", Feedback = "Great work" },
            new MarkInput { StudentId = ali, Score = null });

        Assert.True(saved.Succeeded, saved.Error);
        var sheet = await Sheet();
        Assert.Equal(1, sheet!.MarkedCount);
        Assert.Equal("A", sheet.Rows.Single(r => r.StudentId == sara).LetterGrade);
        Assert.Equal(85.0m, sheet.AveragePercent);
        Assert.Empty((await Report(sara))!.Results);

        Assert.True((await Release()).Succeeded);
        var result = Assert.Single((await Report(sara))!.Results);
        Assert.Equal(34m, result.Score);
        Assert.Equal("Great work", result.Feedback);
        Assert.Empty((await Report(ali))!.Results);   // not marked, nothing to show

        await Mark(new MarkInput { StudentId = sara, Score = 36, LetterGrade = "A" });
        Assert.Equal(36m, Assert.Single((await Report(sara))!.Results).Score);

        Assert.True((await Release(false)).Succeeded);
        Assert.Empty((await Report(sara))!.Results);
    }

    [Fact]
    public async Task Releasing_needs_at_least_one_mark()
    {
        Assert.Equal("Enter at least one mark before releasing the results.", (await Release()).Error);
    }

    [Fact]
    public async Task Invalid_marks_are_refused()
    {
        var outsider = await Seed.StudentAsync(app, "Nada Sami");

        Assert.Equal("Scores must be between 0 and 40.", (await Mark(new MarkInput { StudentId = sara, Score = 41 })).Error);
        Assert.Equal("One of the students is not one of yours.", (await Mark(new MarkInput { StudentId = outsider, Score = 10 })).Error);
        Assert.Equal(0, (await Sheet())!.MarkedCount);
    }

    [Fact]
    public async Task Future_and_draft_exams_cannot_be_marked()
    {
        var future = await Classroom.ExamAsync(app, teacher, math, "Final", DateTime.UtcNow.AddDays(5));
        var draft = await Classroom.ExamAsync(app, teacher, math, "Draft", DateTime.UtcNow.AddDays(-1), published: false);

        var early = await app.Service<TeacherExamService, GroupResult>(s =>
            s.SaveMarksAsync(teacher, future, [new MarkInput { StudentId = sara, Score = 10 }]));
        var hidden = await app.Service<TeacherExamService, GroupResult>(s =>
            s.SaveMarksAsync(teacher, draft, [new MarkInput { StudentId = sara, Score = 10 }]));

        Assert.Equal("Marking opens once the exam has started.", early.Error);
        Assert.Equal("Publish the exam before marking it.", hidden.Error);
    }

    [Fact]
    public async Task Another_of_the_teachers_students_can_be_added_to_the_sheet()
    {
        var science = await Seed.SubjectAsync(app, "Science", "SCI");
        await app.Db(db => { db.TeacherSubjects.Add(new() { TeacherId = teacher, SubjectId = science }); return db.SaveChangesAsync(); });
        var nada = await Seed.StudentAsync(app, "Nada Sami", GradeLevel.Grade7);
        var physics = await Seed.ClassAsync(app, teacher, science, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Physics", hour: 10);
        await Classroom.JoinAsync(app, nada, physics);
        var stranger = await Seed.StudentAsync(app, "Not Mine");

        Assert.Contains((await Sheet())!.OtherStudents, s => s.Id == nada);
        var added = await app.Service<TeacherExamService, GroupResult>(s => s.AddStudentAsync(teacher, examId, nada));
        var refused = await app.Service<TeacherExamService, GroupResult>(s => s.AddStudentAsync(teacher, examId, stranger));

        Assert.True(added.Succeeded, added.Error);
        Assert.Equal("Only your own students can be added.", refused.Error);
        var row = (await Sheet())!.Rows.Single(r => r.StudentId == nada);
        Assert.False(row.IsExpected);
        Assert.True((await Mark(new MarkInput { StudentId = nada, Score = 30 })).Succeeded);
    }
}
