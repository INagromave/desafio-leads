using Leads.Infrastructure.Persistence;
using Leads.Infrastructure.ReadModel;
using Leads.Infrastructure.Subscriptions;

namespace Leads.Api;

/// <summary>One-off commands (`dotnet Leads.Api.dll &lt;command&gt;`): they run and exit, without serving HTTP.</summary>
internal static class MaintenanceCommands
{
    /// <returns>False when the arguments name no command, so the API should start normally.</returns>
    public static async Task<bool> TryRunAsync(WebApplication app, string[] args)
    {
        switch (args.FirstOrDefault())
        {
            // Run with an administrator connection, once per deploy, before the API starts.
            case "migrate":
                await DatabaseInitializer.InitializeAsync(app.Services, CancellationToken.None);
                await AppDatabaseUser.EnsureAsync(
                    app.Services,
                    app.Configuration["Database:AppUserPassword"]
                        ?? throw new InvalidOperationException("Database:AppUserPassword is not configured."),
                    CancellationToken.None);
                Console.WriteLine($"Database migrated; user '{AppDatabaseUser.Name}' is ready.");
                return true;

            // Wipes the read model and replays every event into it.
            case "rebuild-projections":
                await using (var scope = app.Services.CreateAsyncScope())
                {
                    var rebuilder = scope.ServiceProvider.GetRequiredService<ProjectionRebuilder>();
                    Console.WriteLine($"Read model rebuilt from {await rebuilder.RebuildAsync(CancellationToken.None)} events.");
                }

                return true;

            // Sends again the notifications that were given up on after too many failures.
            case "retry-parked":
                var (delivered, stillParked) = await ParkedEventsRetrier.RunAsync(app.Services, CancellationToken.None);
                Console.WriteLine($"Parked events: {delivered} delivered, {stillParked} still parked.");
                return true;

            default:
                return false;
        }
    }
}
