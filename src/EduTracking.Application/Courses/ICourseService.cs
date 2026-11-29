using EduTracking.Application.Common;

namespace EduTracking.Application.Courses;

public interface ICourseService
{
    Task<IReadOnlyList<CourseSummaryDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<Result<CourseDetailsDto>> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<Guid>> CreateAsync(CreateCourseCommand command, CancellationToken cancellationToken = default);
    Task<Result> UpdateAsync(UpdateCourseCommand command, CancellationToken cancellationToken = default);
    Task<Result> ArchiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result> EnrollAsync(EnrollStudentCommand command, CancellationToken cancellationToken = default);
    Task<Result> RecordProgressAsync(RecordProgressCommand command, CancellationToken cancellationToken = default);
    Task<Result> CompleteAsync(CompleteEnrollmentCommand command, CancellationToken cancellationToken = default);
    Task<Result> WithdrawAsync(WithdrawStudentCommand command, CancellationToken cancellationToken = default);
}
