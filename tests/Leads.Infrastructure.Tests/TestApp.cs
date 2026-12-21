using Leads.Domain.Leads;
using Leads.Infrastructure.Outbox;
using Leads.Infrastructure.Persistence;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Leads.Infrastructure.Tests;

public sealed class TestApp(ServiceProvider provider, FakeTimeProvider clock, string emailDirectory) : IAsyncDisposable
{
    public FakeTimeProvider Clock { get; } = clock;

    public string EmailDirectory { get; } = emailDirectory;

    /// <summary>A unit of work, like one HTTP request: its own scope and DbContext.</summary>
    public TestScope Scope() => new(provider.CreateAsyncScope());

    public async Task<Lead> AddLeadAsync(int id, decimal price, DateTimeOffset? createdAt = null)
    {
        await using var scope = Scope();
        var lead = Lead.Create(
            new LeadId(id),
            Contact.Create("Chris", "Sanderson", "04987654321", "another.fake@hipmail.com").Value,
            Suburb.Create("Quinns Rocks", "6030").Value,
            "Home Renovations",
            "Convert the front building into a self contained living area.",
            Money.Create(price).Value,
            createdAt ?? Clock.GetUtcNow().AddDays(-1)).Value;
        scope.Db.Leads.Add(lead);
        await scope.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return lead;
    }

    public async Task<int> DispatchOutboxAsync()
    {
        await using var scope = Scope();
        return await scope.Get<OutboxDispatcher>().DispatchPendingAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await provider.DisposeAsync();
        Directory.Delete(EmailDirectory, recursive: true);
    }
}

public sealed class TestScope(AsyncServiceScope scope) : IAsyncDisposable
{
    public LeadsDbContext Db => Get<LeadsDbContext>();

    public IMediator Mediator => Get<IMediator>();

    public T Get<T>()
        where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

    public ValueTask DisposeAsync() => scope.DisposeAsync();
}
