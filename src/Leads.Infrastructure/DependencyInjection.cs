using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Infrastructure.Email;
using Leads.Infrastructure.Outbox;
using Leads.Infrastructure.Persistence;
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

        services.AddSingleton<DomainEventsToOutboxInterceptor>();
        services.AddDbContext<LeadsDbContext>((provider, options) => options
            .UseSqlServer(connectionString)
            .AddInterceptors(provider.GetRequiredService<DomainEventsToOutboxInterceptor>()));

        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<LeadsDbContext>());
        services.AddScoped<ILeadRepository, LeadRepository>();
        services.AddScoped<ILeadQueries, LeadQueries>();

        services.AddScoped<OutboxDispatcher>();
        services.AddHostedService<OutboxProcessor>();
        services.AddOptions<OutboxOptions>().Bind(configuration.GetSection(OutboxOptions.SectionName));

        services.AddSingleton<IEmailSender, FakeEmailSender>();
        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.SectionName));
        services.AddOptions<SalesNotificationOptions>().Bind(configuration.GetSection(SalesNotificationOptions.SectionName));

        return services;
    }
}
