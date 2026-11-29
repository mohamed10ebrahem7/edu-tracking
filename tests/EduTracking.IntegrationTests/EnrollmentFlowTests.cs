using EduTracking.Application.Common;
using EduTracking.Application.Courses;
using EduTracking.Application.Dashboard;
using EduTracking.Application.Students;
using EduTracking.Domain.Courses.Events;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.IntegrationTests;

public sealed class EnrollmentFlowTests : IAsyncLifetime
{
    private readonly AppFixture _app = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private Task<T> Students<T>(Func<IStudentService, Task<T>> f) =>
        _app.Scope(sp => f(sp.GetRequiredService<IStudentService>()));

    private Task<T> Courses<T>(Func<ICourseService, Task<T>> f) =>
        _app.Scope(sp => f(sp.GetRequiredService<ICourseService>()));

    private async Task<Guid> RegisterAsync(string first, string email)
    {
        var result = await Students(s => s.RegisterAsync(new RegisterStudentCommand(first, "Tester", email)));
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value;
    }

    private async Task<Guid> CreateCourseAsync(string code, int capacity = 10)
    {
        var result = await Courses(c => c.CreateAsync(new CreateCourseCommand(code, "A course", "About it", capacity)));
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value;
    }

    [Fact]
    public async Task Full_enrollment_lifecycle_is_persisted_across_requests()
    {
        var studentId = await RegisterAsync("Ada", "ada@example.com");
        var courseId = await CreateCourseAsync("CS-101");

        Assert.True((await Courses(c => c.EnrollAsync(new EnrollStudentCommand(courseId, studentId)))).IsSuccess);
        Assert.True((await Courses(c => c.RecordProgressAsync(new RecordProgressCommand(courseId, studentId, 50)))).IsSuccess);
        Assert.True((await Courses(c => c.CompleteAsync(new CompleteEnrollmentCommand(courseId, studentId, 91.5m)))).IsSuccess);

        var course = (await Courses(c => c.GetDetailsAsync(courseId))).Value;
        var entry = Assert.Single(course.Roster);
        Assert.Equal("Ada Tester", entry.StudentName);
        Assert.Equal("Completed", entry.Status);
        Assert.Equal(100, entry.ProgressPercent);
        Assert.Equal(91.5m, entry.Score);
        Assert.Equal("A", entry.LetterGrade);

        var student = (await Students(s => s.GetDetailsAsync(studentId))).Value;
        Assert.Equal("CS-101", Assert.Single(student.Enrollments).CourseCode);
        Assert.Equal(91.5m, student.AverageScore);

        var dashboard = await _app.Scope(sp => sp.GetRequiredService<IDashboardService>().GetAsync());
        Assert.Equal(new DashboardDto(1, 1, 0, 1, 91.5m), dashboard);

        Assert.Collection(_app.Events.Received,
            e => Assert.IsType<StudentEnrolled>(e),
            e => Assert.IsType<EnrollmentCompleted>(e));
    }

    [Fact]
    public async Task Duplicate_email_is_a_conflict_regardless_of_case()
    {
        await RegisterAsync("Ada", "ada@example.com");

        var result = await Students(s => s.RegisterAsync(new RegisterStudentCommand("Other", "Person", "ADA@example.com")));

        Assert.Equal(ErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task Duplicate_course_code_is_a_conflict()
    {
        await CreateCourseAsync("CS-101");

        var result = await Courses(c => c.CreateAsync(new CreateCourseCommand("cs-101", "Again", null, 5)));

        Assert.Equal(ErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task Broken_business_rules_come_back_as_validation_errors()
    {
        var courseId = await CreateCourseAsync("ART-1", capacity: 1);
        var ada = await RegisterAsync("Ada", "ada@example.com");
        var grace = await RegisterAsync("Grace", "grace@example.com");
        await Courses(c => c.EnrollAsync(new EnrollStudentCommand(courseId, ada)));

        var result = await Courses(c => c.EnrollAsync(new EnrollStudentCommand(courseId, grace)));

        Assert.Equal(ErrorKind.Validation, result.Error?.Kind);
        Assert.Contains("full", result.Error!.Message);
    }

    [Fact]
    public async Task Missing_records_are_not_found()
    {
        var result = await Courses(c => c.EnrollAsync(new EnrollStudentCommand(Guid.NewGuid(), Guid.NewGuid())));
        Assert.Equal(ErrorKind.NotFound, result.Error?.Kind);
        Assert.Equal(ErrorKind.NotFound, (await Students(s => s.GetDetailsAsync(Guid.NewGuid()))).Error?.Kind);
    }

    [Fact]
    public async Task Updating_a_student_keeps_their_own_email_available()
    {
        var id = await RegisterAsync("Ada", "ada@example.com");

        var result = await Students(s => s.UpdateAsync(new UpdateStudentCommand(id, "Augusta Ada", "King", "ada@example.com")));

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("Augusta Ada King", (await Students(s => s.GetDetailsAsync(id))).Value.FullName);
    }
}
