using EduTracking.Application.Students;
using EduTracking.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.IntegrationTests;

public sealed class StudentPortalTests : IAsyncLifetime
{
    private readonly TestApp app = new();

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Header_shows_the_students_name_and_grade()
    {
        var id = await Seed.StudentAsync(app, "Sara Ali", GradeLevel.Grade9);

        var header = await app.Service<StudentPortalService, StudentProfileHeader?>(s => s.GetHeaderAsync(id));

        Assert.NotNull(header);
        Assert.Equal("Sara Ali", header.FullName);
        Assert.Equal("Grade 9", header.Subtitle);
    }

    [Fact]
    public async Task Deactivated_or_non_student_accounts_get_no_portal()
    {
        var inactive = await Seed.StudentAsync(app, "Old Student", configure: u => u.IsActive = false);
        var teacher = await Seed.TeacherAsync(app, await Seed.SubjectAsync(app));

        Assert.Null(await app.Service<StudentPortalService, StudentProfileHeader?>(s => s.GetHeaderAsync(inactive)));
        Assert.Null(await app.Service<StudentPortalService, StudentProfileHeader?>(s => s.GetHeaderAsync(teacher)));
    }

    [Fact]
    public async Task Seeded_class_has_weekly_meetings()
    {
        var subject = await Seed.SubjectAsync(app);
        var teacher = await Seed.TeacherAsync(app, subject);
        var start = Seed.Tomorrow();

        var groupId = await Seed.ClassAsync(app, teacher, subject, start, start.DayOfWeek, weeks: 3);

        var meetings = await app.Db(db => Task.FromResult(db.Sessions.Count(s => s.ClassGroupId == groupId)));
        Assert.Equal(3, meetings);
    }
}
