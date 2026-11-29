namespace EduTracking.Domain.Common;

/// <summary>Commits all changes made to aggregates within a business transaction.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
