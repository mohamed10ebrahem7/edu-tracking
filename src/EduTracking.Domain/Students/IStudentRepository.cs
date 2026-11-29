namespace EduTracking.Domain.Students;

/// <summary>Collection-like access to <see cref="Student"/> aggregates. Implemented in Infrastructure.</summary>
public interface IStudentRepository
{
    Task<Student?> GetByIdAsync(StudentId id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Student>> ListAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Student>> ListByIdsAsync(IEnumerable<StudentId> ids, CancellationToken cancellationToken = default);

    Task<bool> EmailExistsAsync(Email email, StudentId? excludingId = null, CancellationToken cancellationToken = default);

    void Add(Student student);
}
