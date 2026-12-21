using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Domain.Leads;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Leads.Application.Tests;

/// <summary>The real application wiring (MediatR, pipeline, validators) over in-memory ports.</summary>
internal sealed class TestHost : IDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public TestHost()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<ILeadRepository>(Leads);
        services.AddSingleton<IUnitOfWork>(Leads);
        services.AddSingleton<ILeadQueries>(Queries);
        services.AddSingleton<IEmailSender>(Email);
        services.AddApplication();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        // Like an HTTP request in the API: scoped services (validators) live in a scope.
        _scope = _provider.CreateScope();
    }

    public FakeTimeProvider Clock { get; } = new(Now);

    public InMemoryLeads Leads { get; } = new();

    public StubLeadQueries Queries { get; } = new();

    public CapturingEmailSender Email { get; } = new();

    public IMediator Mediator => _scope.ServiceProvider.GetRequiredService<IMediator>();

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    /// <summary>A lead as if already stored: LeadCreated is history, not a pending event.</summary>
    public static Lead NewLead(int id = 5577421, decimal price = 62m) =>
        Lead.FromHistory(
        [
            new LeadCreated(
                new LeadId(id),
                Contact.Create("Bill", "Smith", "0412345678", "bill@mailinator.com").Value,
                Suburb.Create("Yanderra", "2574").Value,
                "Painters",
                "Need to paint 2 aluminum windows and a sliding glass door",
                Money.Create(price).Value,
                Now.AddDays(-1)),
        ]);
}

internal sealed class InMemoryLeads : ILeadRepository, IUnitOfWork
{
    private readonly Dictionary<LeadId, Lead> _leads = [];

    public int Lookups { get; private set; }

    public int Saves { get; private set; }

    public Lead Add(Lead lead)
    {
        _leads.Add(lead.Id, lead);
        return lead;
    }

    void ILeadRepository.Add(Lead lead) => Add(lead);

    public Task<Lead?> GetByIdAsync(LeadId id, CancellationToken cancellationToken)
    {
        Lookups++;
        return Task.FromResult(_leads.GetValueOrDefault(id));
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        Saves++;
        return Task.CompletedTask;
    }
}

internal sealed class StubLeadQueries : ILeadQueries
{
    public List<InvitedLeadResponse> Invited { get; } = [];

    public List<AcceptedLeadResponse> Accepted { get; } = [];

    public (LeadCursor? After, int Limit)? LastRequest { get; private set; }

    public Task<Page<InvitedLeadResponse>> ListInvitedAsync(LeadCursor? after, int limit, CancellationToken cancellationToken)
    {
        LastRequest = (after, limit);
        return Task.FromResult(new Page<InvitedLeadResponse>(Invited, null));
    }

    public Task<Page<AcceptedLeadResponse>> ListAcceptedAsync(LeadCursor? after, int limit, CancellationToken cancellationToken)
    {
        LastRequest = (after, limit);
        return Task.FromResult(new Page<AcceptedLeadResponse>(Accepted, null));
    }
}

internal sealed class CapturingEmailSender : IEmailSender
{
    public List<EmailMessage> Sent { get; } = [];

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Sent.Add(message);
        return Task.CompletedTask;
    }
}
