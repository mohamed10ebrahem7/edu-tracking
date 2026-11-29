using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduTracking.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tooling to create SQL Server migrations, e.g.
/// <c>dotnet ef migrations add Name -p src/EduTracking.Infrastructure</c>.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<EduTrackingDbContext>
{
    public EduTrackingDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<EduTrackingDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=EduTracking;Trusted_Connection=True")
            .Options;
        return new EduTrackingDbContext(options);
    }
}
