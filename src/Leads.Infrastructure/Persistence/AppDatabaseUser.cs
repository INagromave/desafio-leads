using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Leads.Infrastructure.Persistence;

/// <summary>
/// The least-privilege SQL user the API runs as. It can append and read events but has no
/// permission to update, delete or truncate them, nor to change the schema.
/// </summary>
public static class AppDatabaseUser
{
    public const string Name = "leads_app";

    // QUOTENAME returns NULL above this length.
    private const int MaxPasswordLength = 128;

    /// <summary>Creates the user (or updates its password) and its grants. Needs an administrator connection.</summary>
    public static async Task EnsureAsync(IServiceProvider services, string password, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(password.Length, MaxPasswordLength, nameof(password));

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LeadsDbContext>();

        // CREATE LOGIN takes no parameters: the password goes in as one, then is quoted by the server.
        await db.Database.ExecuteSqlAsync(
            $"""
            DECLARE @statement nvarchar(max) =
                CASE WHEN SUSER_ID(N'leads_app') IS NULL THEN N'CREATE' ELSE N'ALTER' END
                + N' LOGIN leads_app WITH PASSWORD = ' + QUOTENAME({password}, N'''');
            EXEC (@statement);

            IF DATABASE_PRINCIPAL_ID(N'leads_app') IS NULL
                CREATE USER leads_app FOR LOGIN leads_app;

            GRANT SELECT, INSERT ON EventStream TO leads_app;
            GRANT SELECT, INSERT, UPDATE, DELETE ON Leads TO leads_app;
            GRANT SELECT, INSERT, UPDATE ON SubscriptionCheckpoints TO leads_app;
            GRANT SELECT, INSERT, UPDATE, DELETE ON ParkedEvents TO leads_app;
            """,
            cancellationToken);
    }
}
