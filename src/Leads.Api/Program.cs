using Leads.Api;
using Leads.Api.Endpoints;
using Leads.Application;
using Leads.Infrastructure;
using Leads.Infrastructure.Persistence;
using Leads.Infrastructure.ReadModel;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ConcurrencyConflictExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<LeadsDbContext>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .WithMethods(HttpMethods.Get, HttpMethods.Post)
    .AllowAnyHeader()));

var app = builder.Build();

// `dotnet Leads.Api.dll rebuild-projections`: wipes the read model and replays every event into it.
if (args.Contains("rebuild-projections", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var replayed = await scope.ServiceProvider.GetRequiredService<ProjectionRebuilder>().RebuildAsync(CancellationToken.None);
    Console.WriteLine($"Read model rebuilt from {replayed} events.");
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapLeadEndpoints();
app.MapHealthChecks("/health");

if (app.Configuration.GetValue("Database:InitializeOnStartup", defaultValue: false))
{
    await DatabaseInitializer.InitializeAsync(app.Services, app.Lifetime.ApplicationStopping);
}

await app.RunAsync();

/// <summary>Entry point, exposed for WebApplicationFactory in the API tests.</summary>
public partial class Program;
