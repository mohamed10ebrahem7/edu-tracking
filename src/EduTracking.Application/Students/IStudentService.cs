using EduTracking.Application.Common;

namespace EduTracking.Application.Students;

public interface IStudentService
{
    Task<IReadOnlyList<StudentSummaryDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<Result<StudentDetailsDto>> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<Guid>> RegisterAsync(RegisterStudentCommand command, CancellationToken cancellationToken = default);
    Task<Result> UpdateAsync(UpdateStudentCommand command, CancellationToken cancellationToken = default);
    Task<Result> DeactivateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result> ReactivateAsync(Guid id, CancellationToken cancellationToken = default);
}
