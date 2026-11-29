using EduTracking.Application.Common;
using EduTracking.Domain.Common;
using EduTracking.Domain.Courses;
using EduTracking.Domain.Students;

namespace EduTracking.Application.Students;

internal sealed class StudentService(
    IStudentRepository students,
    ICourseRepository courses,
    IUnitOfWork unitOfWork,
    IClock clock) : IStudentService
{
    public async Task<IReadOnlyList<StudentSummaryDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var all = await students.ListAsync(cancellationToken);
        return all
            .OrderBy(s => s.Name.LastName).ThenBy(s => s.Name.FirstName)
            .Select(s => new StudentSummaryDto(s.Id.Value, s.Name.FullName, s.Email.Value, s.IsActive, s.RegisteredOnUtc))
            .ToList();
    }

    public async Task<Result<StudentDetailsDto>> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var studentId = new StudentId(id);
        var student = await students.GetByIdAsync(studentId, cancellationToken);
        if (student is null)
            return StudentNotFound();

        var studentCourses = await courses.ListByStudentAsync(studentId, cancellationToken);
        var enrollments = studentCourses
            .SelectMany(c => c.Enrollments.Where(e => e.StudentId == studentId).Select(e => (Course: c, Enrollment: e)))
            .OrderByDescending(x => x.Enrollment.EnrolledOnUtc)
            .Select(x => new StudentEnrollmentDto(
                x.Course.Id.Value,
                x.Course.Code.Value,
                x.Course.Title,
                x.Enrollment.Status.ToString(),
                x.Enrollment.ProgressPercent,
                x.Enrollment.FinalGrade?.Score,
                x.Enrollment.FinalGrade?.Letter,
                x.Enrollment.EnrolledOnUtc))
            .ToList();

        return new StudentDetailsDto(student.Id.Value, student.Name.FirstName, student.Name.LastName,
            student.Name.FullName, student.Email.Value, student.IsActive, student.RegisteredOnUtc, enrollments);
    }

    public Task<Result<Guid>> RegisterAsync(RegisterStudentCommand command, CancellationToken cancellationToken = default) =>
        UseCase.RunAsync<Guid>(async () =>
        {
            var name = PersonName.Create(command.FirstName, command.LastName);
            var email = Email.Create(command.Email);

            if (await students.EmailExistsAsync(email, cancellationToken: cancellationToken))
                return EmailTaken(email);

            var student = Student.Register(name, email, clock.UtcNow);
            students.Add(student);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return student.Id.Value;
        });

    public Task<Result> UpdateAsync(UpdateStudentCommand command, CancellationToken cancellationToken = default) =>
        UseCase.RunAsync(async () =>
        {
            var student = await students.GetByIdAsync(new StudentId(command.Id), cancellationToken);
            if (student is null)
                return StudentNotFound();

            var name = PersonName.Create(command.FirstName, command.LastName);
            var email = Email.Create(command.Email);

            if (await students.EmailExistsAsync(email, student.Id, cancellationToken))
                return EmailTaken(email);

            student.UpdateDetails(name, email);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        });

    public Task<Result> DeactivateAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, s => s.Deactivate(), cancellationToken);

    public Task<Result> ReactivateAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, s => s.Reactivate(), cancellationToken);

    private Task<Result> ChangeAsync(Guid id, Action<Student> change, CancellationToken cancellationToken) =>
        UseCase.RunAsync(async () =>
        {
            var student = await students.GetByIdAsync(new StudentId(id), cancellationToken);
            if (student is null)
                return StudentNotFound();

            change(student);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        });

    private static Error StudentNotFound() => Error.NotFound("Student not found.");

    private static Error EmailTaken(Email email) => Error.Conflict($"A student with email {email} already exists.");
}
