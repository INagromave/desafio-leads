using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Leads.Api.Tests.SqlServerContainer))]

namespace Leads.Api.Tests;

public sealed class SqlServerContainer : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public string NewDatabaseConnectionString() =>
        new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = $"leads_api_{Guid.NewGuid():N}",
        }.ConnectionString;

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}

/// <summary>The real API (Program.cs) over its own seeded database, with fast subscription polling.</summary>
public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public string EmailDirectory { get; } = Directory.CreateTempSubdirectory("leads-api-emails-").FullName;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Leads", connectionString);
        builder.UseSetting("Database:InitializeOnStartup", "true");
        builder.UseSetting("Email:OutputDirectory", EmailDirectory);
        builder.UseSetting("Subscriptions:PollingInterval", "00:00:00.200");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        Directory.Delete(EmailDirectory, recursive: true);
    }
}
