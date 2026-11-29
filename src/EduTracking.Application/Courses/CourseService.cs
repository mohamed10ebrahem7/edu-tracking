using EduTracking.Application.Common;
using EduTracking.Domain.Common;
using EduTracking.Domain.Courses;
using EduTracking.Domain.Students;

namespace EduTracking.Application.Courses;

internal sealed class CourseService(
    ICourseRepository courses,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    IClock clock) : ICourseService
{
    public async Task<IReadOnlyList<CourseSummaryDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var all = await courses.ListAsync(cancellationToken);
        return all
            .OrderBy(c => c.IsArchived).ThenBy(c => c.Code.Value)
            .Select(c => new CourseSummaryDto(c.Id.Value, c.Code.Value, c.Title, c.Capacity, c.ActiveEnrollmentCount, c.IsArchived))
            .ToList();
    }

    public async Task<Result<CourseDetailsDto>> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var course = await courses.GetByIdAsync(new CourseId(id), cancellationToken);
        if (course is null)
            return CourseNotFound();

        var enrolled = await students.ListByIdsAsync(course.Enrollments.Select(e => e.StudentId).Distinct(), cancellationToken);
        var names = enrolled.ToDictionary(s => s.Id, s => s.Name.FullName);

        var roster = course.Enrollments
            .OrderBy(e => e.Status).ThenBy(e => names.GetValueOrDefault(e.StudentId))
            .Select(e => new RosterEntryDto(
                e.StudentId.Value,
                names.GetValueOrDefault(e.StudentId, "(unknown student)"),
                e.Status.ToString(),
                e.ProgressPercent,
                e.FinalGrade?.Score,
                e.FinalGrade?.Letter,
                e.EnrolledOnUtc))
            .ToList();

        return new CourseDetailsDto(course.Id.Value, course.Code.Value, course.Title, course.Description,
            course.Capacity, course.AvailableSeats, course.IsArchived, roster);
    }

    public Task<Result<Guid>> CreateAsync(CreateCourseCommand command, CancellationToken cancellationToken = default) =>
        UseCase.RunAsync<Guid>(async () =>
        {
            var code = CourseCode.Create(command.Code);
            if (await courses.CodeExistsAsync(code, cancellationToken))
                return Error.Conflict($"A course with code {code} already exists.");

            var course = Course.Create(code, command.Title, command.Description, command.Capacity);
            courses.Add(course);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return course.Id.Value;
        });

    public Task<Result> UpdateAsync(UpdateCourseCommand command, CancellationToken cancellationToken = default) =>
        ChangeAsync(command.Id, c => c.UpdateDetails(command.Title, command.Description, command.Capacity), cancellationToken);

    public Task<Result> ArchiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, c => c.Archive(), cancellationToken);

    public Task<Result> EnrollAsync(EnrollStudentCommand command, CancellationToken cancellationToken = default) =>
        UseCase.RunAsync(async () =>
        {
            var course = await courses.GetByIdAsync(new CourseId(command.CourseId), cancellationToken);
            if (course is null)
                return CourseNotFound();

            var student = await students.GetByIdAsync(new StudentId(command.StudentId), cancellationToken);
            if (student is null)
                return Error.NotFound("Student not found.");

            course.Enroll(student, clock.UtcNow);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        });

    public Task<Result> RecordProgressAsync(RecordProgressCommand command, CancellationToken cancellationToken = default) =>
        ChangeAsync(command.CourseId,
            c => c.RecordProgress(new StudentId(command.StudentId), command.ProgressPercent), cancellationToken);

    public Task<Result> CompleteAsync(CompleteEnrollmentCommand command, CancellationToken cancellationToken = default) =>
        ChangeAsync(command.CourseId,
            c => c.CompleteEnrollment(new StudentId(command.StudentId), Grade.Create(command.Score), clock.UtcNow),
            cancellationToken);

    public Task<Result> WithdrawAsync(WithdrawStudentCommand command, CancellationToken cancellationToken = default) =>
        ChangeAsync(command.CourseId, c => c.Withdraw(new StudentId(command.StudentId), clock.UtcNow), cancellationToken);

    private Task<Result> ChangeAsync(Guid id, Action<Course> change, CancellationToken cancellationToken) =>
        UseCase.RunAsync(async () =>
        {
            var course = await courses.GetByIdAsync(new CourseId(id), cancellationToken);
            if (course is null)
                return CourseNotFound();

            change(course);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        });

    private static Error CourseNotFound() => Error.NotFound("Course not found.");
}
