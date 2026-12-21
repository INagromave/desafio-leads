using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Infrastructure.Email;
using Leads.Infrastructure.EventStore;
using Leads.Infrastructure.Persistence;
using Leads.Infrastructure.ReadModel;
using Leads.Infrastructure.Subscriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leads.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Leads";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<LeadsDbContext>(options => options.UseSqlServer(connectionString));

        // Write side: event-sourced aggregates, appended with the inline projection.
        services.AddScoped<AggregateTracker>();
        services.AddScoped<ILeadRepository, EventSourcedLeadRepository>();
        services.AddScoped<IUnitOfWork, EventStoreUnitOfWork>();

        // Read side.
        services.AddScoped<ILeadQueries, LeadQueries>();
        services.AddScoped<ProjectionRebuilder>();

        // Side effects: asynchronous subscription to the event store.
        services.AddScoped<NotificationSubscription>();
        services.AddHostedService<SubscriptionProcessor>();
        services.AddOptions<SubscriptionOptions>().Bind(configuration.GetSection(SubscriptionOptions.SectionName));

        services.AddSingleton<IEmailSender, FakeEmailSender>();
        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.SectionName));
        services.AddOptions<SalesNotificationOptions>().Bind(configuration.GetSection(SalesNotificationOptions.SectionName));

        return services;
    }
}
