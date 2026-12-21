using Leads.Application;
using Leads.Application.Abstractions;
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
    public async Task<TestApp> CreateAppAsync(bool seed = false, IEmailSender? emailSender = null)
    {
        var connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = $"leads_{Guid.NewGuid():N}",
        }.ConnectionString;

        var app = BuildApp(connectionString, emailSender);
        await using var scope = app.Scope();
        if (seed)
        {
            await DatabaseInitializer.InitializeAsync(scope.Get<IServiceProvider>(), TestContext.Current.CancellationToken);
        }
        else
        {
            await scope.Db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        return app;
    }

    /// <summary>The same database, through the restricted user the API runs as in docker-compose.</summary>
    public async Task<TestApp> ConnectAsAppUserAsync(TestApp admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        const string password = "Restricted@'Quoted'1";
        await using var scope = admin.Scope();
        await AppDatabaseUser.EnsureAsync(scope.Get<IServiceProvider>(), password, TestContext.Current.CancellationToken);

        return BuildApp(new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = scope.Db.Database.GetDbConnection().Database,
            UserID = AppDatabaseUser.Name,
            Password = password,
        }.ConnectionString);
    }

    private static TestApp BuildApp(string connectionString, IEmailSender? emailSender = null)
    {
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
        if (emailSender is not null)
        {
            services.AddSingleton(emailSender); // the last registration wins
        }

        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        return new TestApp(provider, clock, emailDirectory);
    }
}
