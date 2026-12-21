using Leads.Application;
using Leads.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Leads.Infrastructure.Tests.SqlServerFixture))]

namespace Leads.Infrastructure.Tests;

/// <summary>One SQL Server container for the whole run; each test gets its own database.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    /// <summary>Real application + infrastructure wiring over a fresh, migrated database.</summary>
    public async Task<TestApp> CreateAppAsync(bool seed = false)
    {
        var connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = $"leads_{Guid.NewGuid():N}",
        }.ConnectionString;

        var emailDirectory = Directory.CreateTempSubdirectory("leads-emails-").FullName;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Leads"] = connectionString,
                ["Email:OutputDirectory"] = emailDirectory,
                ["Subscriptions:MaxAttempts"] = "3",
            })
            .Build();

        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 1, 5, 9, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(clock)
            .AddApplication()
            .AddInfrastructure(configuration);

        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        var app = new TestApp(provider, clock, emailDirectory);

        if (seed)
        {
            await DatabaseInitializer.InitializeAsync(provider, TestContext.Current.CancellationToken);
        }
        else
        {
            await using var scope = app.Scope();
            await scope.Db.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
            await scope.Db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        return app;
    }
}
