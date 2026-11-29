using EduTracking.Application.Events;
using EduTracking.Domain.Common;
using EduTracking.Domain.Courses;
using EduTracking.Domain.Students;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Infrastructure.Persistence;

/// <summary>
/// EF Core context and unit of work. After a successful save it publishes the domain events
/// that the saved aggregates raised.
/// </summary>
public sealed class EduTrackingDbContext(
    DbContextOptions<EduTrackingDbContext> options,
    IDomainEventDispatcher? dispatcher = null) : DbContext(options), IUnitOfWork
{
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Course> Courses => Set<Course>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EduTrackingDbContext).Assembly);

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var aggregates = ChangeTracker.Entries<IHasDomainEvents>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0)
            .ToList();

        var events = aggregates.SelectMany(a => a.DomainEvents).ToList();
        aggregates.ForEach(a => a.ClearDomainEvents());

        var written = await base.SaveChangesAsync(cancellationToken);

        if (dispatcher is not null && events.Count > 0)
            await dispatcher.DispatchAsync(events, cancellationToken);

        return written;
    }
}
