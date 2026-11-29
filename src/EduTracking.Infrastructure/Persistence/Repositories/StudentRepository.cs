using EduTracking.Domain.Students;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Infrastructure.Persistence.Repositories;

internal sealed class StudentRepository(EduTrackingDbContext db) : IStudentRepository
{
    public Task<Student?> GetByIdAsync(StudentId id, CancellationToken cancellationToken = default) =>
        db.Students.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Student>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Students.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Student>> ListByIdsAsync(
        IEnumerable<StudentId> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0)
            return [];

        return await db.Students.AsNoTracking().Where(s => idList.Contains(s.Id)).ToListAsync(cancellationToken);
    }

    public Task<bool> EmailExistsAsync(
        Email email, StudentId? excludingId = null, CancellationToken cancellationToken = default)
    {
        var query = db.Students.Where(s => s.Email == email);
        if (excludingId is { } excluded)
            query = query.Where(s => s.Id != excluded);

        return query.AnyAsync(cancellationToken);
    }

    public void Add(Student student) => db.Students.Add(student);
}
