using EduTracking.Application;
using EduTracking.Application.Events;
using EduTracking.Domain.Common;
using EduTracking.Infrastructure;
using EduTracking.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.IntegrationTests;

/// <summary>
/// Wires the real Application and Infrastructure layers against an in-memory SQLite database.
/// Each test gets its own database; <see cref="Scope"/> mimics one web request.
/// </summary>
public sealed class AppFixture : IAsyncDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly ServiceProvider _provider;

    public RecordingHandler Events { get; } = new();

    public AppFixture()
    {
        var connectionString = $"Data Source=test-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        _keepAlive = new SqliteConnection(connectionString);
        _keepAlive.Open(); // an in-memory database lives as long as one connection is open

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Provider"] = DatabaseProviders.Sqlite,
            ["ConnectionStrings:EduTracking"] = connectionString,
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(configuration);
        services.AddSingleton<IDomainEventHandler<Domain.Courses.Events.StudentEnrolled>>(Events);
        services.AddSingleton<IDomainEventHandler<Domain.Courses.Events.EnrollmentCompleted>>(Events);
        _provider = services.BuildServiceProvider(validateScopes: true);

        _provider.InitializeDatabaseAsync().GetAwaiter().GetResult();
    }

    public async Task<T> Scope<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        await _keepAlive.DisposeAsync();
    }

    public sealed class RecordingHandler :
        IDomainEventHandler<Domain.Courses.Events.StudentEnrolled>,
        IDomainEventHandler<Domain.Courses.Events.EnrollmentCompleted>
    {
        public List<IDomainEvent> Received { get; } = [];

        public Task HandleAsync(Domain.Courses.Events.StudentEnrolled e, CancellationToken ct = default)
        {
            Received.Add(e);
            return Task.CompletedTask;
        }

        public Task HandleAsync(Domain.Courses.Events.EnrollmentCompleted e, CancellationToken ct = default)
        {
            Received.Add(e);
            return Task.CompletedTask;
        }
    }
}
