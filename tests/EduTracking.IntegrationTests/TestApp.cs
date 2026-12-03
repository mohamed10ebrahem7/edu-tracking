using EduTracking.Application.Common;
using EduTracking.Application;
using EduTracking.Domain.Identity;
using EduTracking.Infrastructure.Persistence;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduTracking.IntegrationTests;

/// <summary>
/// The real Application services and ApplicationDbContext over an in-memory SQLite
/// database, one per test. <see cref="Run{T}"/> gives each call its own scope, like a request.
/// </summary>
public sealed class TestApp : IAsyncDisposable
{
    private readonly SqliteConnection? ownedConnection;
    private readonly ServiceProvider provider;

    public TestApp() : this(OpenConnection(), owned: true) { }

    /// <summary>Shares <paramref name="connection"/> with a running <see cref="WebApp"/>.</summary>
    public TestApp(SqliteConnection connection) : this(connection, owned: false) { }

    private TestApp(SqliteConnection connection, bool owned)
    {
        ownedConnection = owned ? connection : null;

        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ApplicationDbContext>(_ => new SqliteTestDbContext(options));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireNonAlphanumeric = false;
                o.User.RequireUniqueEmail = false;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddErrorDescriber<EduTracking.Application.Localization.LocalizedIdentityErrors>();
        services.AddApplication();

        provider = services.BuildServiceProvider(validateScopes: true);

        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    private static SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        return connection;
    }

    public async Task<T> Run<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = provider.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public Task Run(Func<IServiceProvider, Task> action) =>
        Run(async sp => { await action(sp); return 0; });

    public Task<T> Service<TService, T>(Func<TService, Task<T>> action) where TService : notnull =>
        Run(sp => action(sp.GetRequiredService<TService>()));

    /// <summary>Sends a command or query through MediatR, as a controller would.</summary>
    public Task<T> Send<T>(IRequest<T> request) =>
        Run(sp => sp.GetRequiredService<ISender>().Send(request));

    public Task Send(IRequest request) =>
        Run(sp => sp.GetRequiredService<ISender>().Send(request));

    public Task<T> Db<T>(Func<ApplicationDbContext, Task<T>> action) =>
        Run(sp => action(sp.GetRequiredService<ApplicationDbContext>()));

    public async ValueTask DisposeAsync()
    {
        await provider.DisposeAsync();
        if (ownedConnection is not null)
        {
            await ownedConnection.DisposeAsync();
        }
    }
}

/// <summary>
/// Adapts the production model to SQLite where the two differ: SQLite has no rowversion type,
/// so concurrency stamps become plain columns with an empty default; and it stores decimals as
/// text, which would make check constraints such as PassMarks &lt;= TotalMarks compare
/// alphabetically, so decimals are stored as numbers. Everything else is the production model.
/// </summary>
public sealed class SqliteTestDbContext(DbContextOptions<ApplicationDbContext> options)
    : ApplicationDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        foreach (var entity in builder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties().Where(p => p.IsConcurrencyToken && p.ClrType == typeof(byte[])))
            {
                property.IsConcurrencyToken = false;
                property.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
                property.SetDefaultValue(Array.Empty<byte>());
            }

            foreach (var property in entity.GetProperties().Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            {
                property.SetValueConverter(property.ClrType == typeof(decimal)
                    ? new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal, double>(v => (double)v, v => (decimal)v)
                    : new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal?, double?>(
                        v => v.HasValue ? (double)v.Value : null, v => v.HasValue ? (decimal)v.Value : null));
            }
        }
    }
}
