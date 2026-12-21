using Leads.Api;
using Leads.Api.Endpoints;
using Leads.Application;
using Leads.Infrastructure;
using Leads.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ConcurrencyConflictExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<LeadsDbContext>();

var app = builder.Build();

if (await MaintenanceCommands.TryRunAsync(app, args))
{
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi(); // /openapi/v1.json; nginx does not forward it
app.MapLeadEndpoints();
app.MapHealthChecks("/health");

// Development and tests only; elsewhere the `migrate` command does it with its own credentials.
if (app.Configuration.GetValue("Database:InitializeOnStartup", defaultValue: false))
{
    await DatabaseInitializer.InitializeAsync(app.Services, app.Lifetime.ApplicationStopping);
}

await app.RunAsync();

/// <summary>Entry point, exposed for WebApplicationFactory in the API tests.</summary>
public partial class Program;
