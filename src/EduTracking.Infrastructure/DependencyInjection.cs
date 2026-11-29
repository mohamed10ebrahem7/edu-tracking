using EduTracking.Application.Events;
using EduTracking.Domain.Common;
using EduTracking.Domain.Courses;
using EduTracking.Domain.Students;
using EduTracking.Infrastructure.Events;
using EduTracking.Infrastructure.Persistence;
using EduTracking.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers persistence. <c>Database:Provider</c> selects "SqlServer" (default) or "Sqlite";
    /// the connection string is read from <c>ConnectionStrings:EduTracking</c>.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"] ?? DatabaseProviders.SqlServer;
        var connectionString = configuration.GetConnectionString("EduTracking")
            ?? throw new InvalidOperationException("Connection string 'EduTracking' is not configured.");

        services.AddDbContext<EduTrackingDbContext>(options =>
        {
            if (string.Equals(provider, DatabaseProviders.Sqlite, StringComparison.OrdinalIgnoreCase))
                options.UseSqlite(connectionString);
            else if (string.Equals(provider, DatabaseProviders.SqlServer, StringComparison.OrdinalIgnoreCase))
                options.UseSqlServer(connectionString);
            else
                throw new InvalidOperationException($"Unsupported database provider '{provider}'.");
        });

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<EduTrackingDbContext>());
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        return services;
    }
}

public static class DatabaseProviders
{
    public const string SqlServer = "SqlServer";
    public const string Sqlite = "Sqlite";
}
