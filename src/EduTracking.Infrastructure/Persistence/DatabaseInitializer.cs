using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// Brings the database schema up to date: applies migrations on SQL Server, or creates the
    /// schema directly on SQLite (used for lightweight local development).
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EduTrackingDbContext>();

        if (db.Database.IsSqlServer())
            await db.Database.MigrateAsync(cancellationToken);
        else
            await db.Database.EnsureCreatedAsync(cancellationToken);
    }
}
