using System.Net;
using EduTracking.Application.Admin;
using EduTracking.Application.Booking;
using EduTracking.Application.Teaching;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.IntegrationTests;

public sealed class AdminSubjectsTests : IDisposable
{
    private readonly WebApp web = new();
    private int math;
    private int science;
    private Guid omar;

    public AdminSubjectsTests()
    {
        SetUp().GetAwaiter().GetResult();
    }

    private async Task SetUp()
    {
        await Seed.UserAsync(web.Data, "Hala Admin", AppRoles.Admin);
        math = await Seed.SubjectAsync(web.Data, "Mathematics", "MATH", "الرياضيات");
        science = await Seed.SubjectAsync(web.Data, "Science", "SCI", "العلوم");
        omar = await Seed.TeacherAsync(web.Data, math, "Omar Hassan");
        await web.Data.Db(db =>
        {
            db.TeacherSubjects.Add(new() { TeacherId = omar, SubjectId = science });
            return db.SaveChangesAsync();
        });
        await Seed.ClassAsync(web.Data, omar, math, Seed.Tomorrow(), Seed.Tomorrow().DayOfWeek, title: "Algebra");
    }

    public void Dispose() => web.Dispose();

    private Task<AdminSubjectsViewModel> Page(string? search = null, string? status = null) =>
        web.Data.Send(new GetSubjectsPageQuery("admin", search, status));

    private static SubjectFormViewModel Form(string name, string nameAr, string code) =>
        new() { Name = name, NameAr = nameAr, Code = code };

    [Fact]
    public async Task Lists_subjects_with_what_uses_them()
    {
        var page = await Page();

        var row = page.Subjects.Single(s => s.Id == math);
        Assert.Equal(("الرياضيات", "MATH", 1, 1), (row.NameAr, row.Code, row.Teachers, row.Classes));
        Assert.False(row.CanDelete);
        Assert.Equal("2", page.Stats.Single(s => s.Label == "Subjects").Value);

        Assert.Equal([math], (await Page("رياضيات")).Subjects.Select(s => s.Id));
        Assert.Equal([science], (await Page("sci")).Subjects.Select(s => s.Id));
    }

    [Fact]
    public async Task Creates_and_edits_a_subject_with_both_names()
    {
        var form = Form(" Physics ", "الفيزياء", "phy");
        Assert.True((await web.Data.Send(new CreateSubjectCommand(form))).Succeeded);

        var saved = await web.Data.Send(new GetSubjectForEditQuery(form.Id!.Value));
        Assert.Equal(("Physics", "الفيزياء", "PHY", true), (saved!.Name, saved.NameAr, saved.Code, saved.IsActive));

        saved.NameAr = "علم الفيزياء";
        saved.Description = "Mechanics and waves";
        Assert.True((await web.Data.Send(new UpdateSubjectCommand(saved))).Succeeded);
        Assert.Equal("علم الفيزياء", (await web.Data.Send(new GetSubjectForEditQuery(saved.Id!.Value)))!.NameAr);
    }

    [Theory]
    [InlineData("mathematics", "الجبر", "ALG")]
    [InlineData("Algebra", "الرياضيات", "ALG")]
    [InlineData("Algebra", "الرياضيّات", "ALG")]
    [InlineData("Algebra", "الجبر", "math")]
    public async Task Names_and_codes_must_be_unique(string name, string nameAr, string code)
    {
        var result = await web.Data.Send(new CreateSubjectCommand(Form(name, nameAr, code)));

        Assert.False(result.Succeeded);
        Assert.Equal(2, await web.Data.Db(db => db.Subjects.CountAsync()));
    }

    [Fact]
    public async Task Only_an_unused_subject_can_be_deleted()
    {
        var unused = Form("History", "التاريخ", "HIST");
        await web.Data.Send(new CreateSubjectCommand(unused));

        Assert.True((await Page()).Subjects.Single(s => s.Id == unused.Id).CanDelete);
        Assert.False((await web.Data.Send(new DeleteSubjectCommand(math))).Succeeded);
        Assert.True((await web.Data.Send(new DeleteSubjectCommand(unused.Id!.Value))).Succeeded);
        Assert.Equal(2, await web.Data.Db(db => db.Subjects.CountAsync()));
    }

    [Fact]
    public async Task A_deactivated_subject_is_not_offered_for_new_work_but_keeps_its_history()
    {
        Assert.True((await web.Data.Send(new SetSubjectActiveCommand(science, false))).Succeeded);

        var classChoices = await web.Data.Send(new GetClassSubjectOptionsQuery(omar));
        Assert.Equal([math], classChoices.Select(c => c.Id));

        var bookable = await web.Data.Send(new GetBookableSubjectsQuery());
        Assert.DoesNotContain(bookable, s => s.Id == science);

        var teacherForm = await web.Data.Send(new GetTeacherForEditQuery(omar));
        Assert.DoesNotContain(teacherForm!.AvailableSubjects, s => s.Id == science);

        // Saving the teacher (whose form cannot show Science) keeps the Science link.
        teacherForm.SubjectIds = [math];
        Assert.True((await web.Data.Send(new UpdateTeacherCommand(teacherForm))).Succeeded);
        Assert.True(await web.Data.Db(db => db.TeacherSubjects.AnyAsync(ts => ts.TeacherId == omar && ts.SubjectId == science)));

        Assert.True((await web.Data.Send(new SetSubjectActiveCommand(science, true))).Succeeded);
        Assert.Equal(2, (await web.Data.Send(new GetClassSubjectOptionsQuery(omar))).Count);
    }

    [Fact]
    public async Task Admin_manages_subjects_from_the_browser()
    {
        var browser = await web.SignInAsync("hala.admin");

        var created = await browser.PostFormAsync("/Admin/CreateSubject", "/Admin/CreateSubject", new()
        {
            ["Name"] = "Geography", ["NameAr"] = "الجغرافيا", ["Code"] = "geo", ["IsActive"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        var list = await browser.GetStringAsync("/Admin/Subjects");
        Assert.Contains("الجغرافيا", list);
        Assert.Contains("GEO", list);

        var duplicate = await browser.PostFormAsync("/Admin/CreateSubject", "/Admin/CreateSubject", new()
        {
            ["Name"] = "Geo", ["NameAr"] = "جغرافيا", ["Code"] = "GEO", ["IsActive"] = "true"
        });
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Contains("GEO", await duplicate.Content.ReadAsStringAsync());

        var edit = await browser.GetStringAsync($"/Admin/EditSubject/{math}");
        Assert.Contains("الرياضيات", edit);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Admin/EditSubject/9999")).StatusCode);
    }
}
