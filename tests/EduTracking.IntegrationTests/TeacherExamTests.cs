using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class TeacherExamTests : IAsyncLifetime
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
        var groupId = await Seed.ClassAsync(app, teacher, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
        await Classroom.JoinAsync(app, student, groupId);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    private ExamFormViewModel Form(string title = "Unit 3 test", int? subject = null, bool published = true) => new()
    {
        Title = title,
        SubjectId = subject ?? math,
        GradeLevel = GradeLevel.Grade7,
        TotalMarks = 50,
        PassMarks = 25,
        Date = Seed.Tomorrow().AddDays(10),
        StartTime = new TimeOnly(10, 0),
        DurationMinutes = 45,
        IsPublished = published
    };

    private Task<GroupResult> Create(ExamFormViewModel form, Guid? who = null) =>
        app.Service<TeacherExamService, GroupResult>(s => s.CreateAsync(who ?? teacher, form));

    private Task<GroupResult> Update(ExamFormViewModel form, Guid? who = null) =>
        app.Service<TeacherExamService, GroupResult>(s => s.UpdateAsync(who ?? teacher, form));

    private Task<StudentReportViewModel?> StudentReport() =>
        app.Service<StudentReportService, StudentReportViewModel?>(s => s.GetAsync(student));

    [Fact]
    public async Task Published_exam_is_listed_and_announced_to_the_class()
    {
        var created = await Create(Form());

        Assert.True(created.Succeeded, created.Error);
        var list = await app.Service<TeacherExamService, TeacherExamsViewModel>(s => s.ListAsync(teacher, "T"));
        var row = Assert.Single(list.Upcoming);
        Assert.Equal("Unit 3 test", row.Title);
        Assert.Equal(1, row.Students);
        Assert.Equal(0, row.Marked);
        Assert.Equal(new DateTime(Seed.Tomorrow().AddDays(10), new TimeOnly(10, 0)), row.WhenLocal);

        var upcoming = Assert.Single((await StudentReport())!.UpcomingExams);
        Assert.Equal("Unit 3 test", upcoming.Title);
        Assert.Equal(new DateTime(Seed.Tomorrow().AddDays(10), new TimeOnly(10, 0)), upcoming.WhenLocal);
    }

    [Fact]
    public async Task Drafts_stay_hidden_until_published()
    {
        var created = await Create(Form(published: false));
        Assert.Empty((await StudentReport())!.UpcomingExams);

        var form = Form();
        form.Id = created.GroupId;
        Assert.True((await Update(form)).Succeeded);
        Assert.Single((await StudentReport())!.UpcomingExams);
    }

    [Fact]
    public async Task Invalid_exams_are_refused()
    {
        var science = await Seed.SubjectAsync(app, "Science", "SCI");
        Assert.Equal("Pick one of the subjects you are assigned to teach.", (await Create(Form(subject: science))).Error);

        var badMarks = Form();
        badMarks.PassMarks = 60;
        Assert.Equal("The pass mark must be between 0 and the total marks.", (await Create(badMarks)).Error);

        var noTime = Form();
        noTime.StartTime = null;
        Assert.False((await Create(noTime)).Succeeded);
    }

    [Fact]
    public async Task A_time_skipped_by_daylight_saving_is_refused()
    {
        await app.Db(async db =>
        {
            (await db.Users.SingleAsync(u => u.Id == teacher)).TimeZoneId = "Europe/London";
            return await db.SaveChangesAsync();
        });
        var form = Form();
        form.Date = new DateOnly(2027, 3, 28);   // UK clocks jump from 01:00 to 02:00
        form.StartTime = new TimeOnly(1, 30);

        var result = await Create(form);

        Assert.False(result.Succeeded);
        Assert.Contains("does not exist", result.Error);
    }

    [Fact]
    public async Task Marks_lock_the_marking_scheme_and_prevent_deletion()
    {
        var examId = (await Create(Form())).GroupId;
        await Classroom.MarkExamAsync(app, examId, student, 40);

        var changeTotal = Form();
        changeTotal.Id = examId;
        changeTotal.TotalMarks = 100;
        Assert.Contains("can no longer change", (await Update(changeTotal)).Error);

        var unpublish = Form(published: false);
        unpublish.Id = examId;
        Assert.Equal("Marks have been entered, so the exam must stay published.", (await Update(unpublish)).Error);

        var rename = Form("Unit 3 test (resit)");
        rename.Id = examId;
        rename.Date = Seed.Tomorrow().AddDays(12);
        Assert.True((await Update(rename)).Succeeded);

        var delete = await app.Service<TeacherExamService, GroupResult>(s => s.DeleteAsync(teacher, examId));
        Assert.Equal("Marks have been entered for this exam, so it cannot be deleted.", delete.Error);
    }

    [Fact]
    public async Task Unmarked_exams_can_be_deleted_only_by_their_teacher()
    {
        var examId = (await Create(Form())).GroupId;
        var other = await Seed.TeacherAsync(app, math, "Nour Adel");

        Assert.False((await app.Service<TeacherExamService, GroupResult>(s => s.DeleteAsync(other, examId))).Succeeded);
        Assert.Null(await app.Service<TeacherExamService, ExamFormViewModel?>(s => s.GetForEditAsync(other, examId, "T")));

        Assert.True((await app.Service<TeacherExamService, GroupResult>(s => s.DeleteAsync(teacher, examId))).Succeeded);
        Assert.Empty((await StudentReport())!.UpcomingExams);
    }
}
