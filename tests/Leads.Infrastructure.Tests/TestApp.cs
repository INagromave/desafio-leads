using Leads.Application.Abstractions;
using Leads.Domain.Leads;
using Leads.Infrastructure.Persistence;
using Leads.Infrastructure.Subscriptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Leads.Infrastructure.Tests;

public sealed class TestApp(ServiceProvider provider, FakeTimeProvider clock, string emailDirectory) : IAsyncDisposable
{
    public FakeTimeProvider Clock { get; } = clock;

    public string EmailDirectory { get; } = emailDirectory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A unit of work, like one HTTP request: its own scope, DbContext and tracker.</summary>
    public TestScope Scope() => new(provider.CreateAsyncScope());

    public async Task AddLeadAsync(int id, decimal price, DateTimeOffset? createdAt = null)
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
        scope.Get<ILeadRepository>().Add(lead);
        await scope.Get<IUnitOfWork>().SaveChangesAsync(Ct);
    }

    public async Task<int> RunNotificationsAsync()
    {
        await using var scope = Scope();
        return await scope.Get<NotificationSubscription>().CatchUpAsync(Ct);
    }

    public Task<(int Delivered, int StillParked)> RetryParkedAsync() => ParkedEventsRetrier.RunAsync(provider, Ct);

    internal async Task<SubscriptionCheckpoint> CheckpointAsync()
    {
        await using var scope = Scope();
        return await scope.Db.Checkpoints.AsNoTracking().SingleAsync(Ct);
    }

    /// <summary>Makes the fake e-mail sender fail (its directory becomes a file), or work again.</summary>
    public void BreakEmail(bool broken)
    {
        if (broken)
        {
            Directory.Delete(EmailDirectory, recursive: true);
            File.WriteAllText(EmailDirectory, "not a directory");
        }
        else
        {
            File.Delete(EmailDirectory);
            Directory.CreateDirectory(EmailDirectory);
        }
    }

    public string[] Emails() => Directory.Exists(EmailDirectory) ? Directory.GetFiles(EmailDirectory) : [];

    public async ValueTask DisposeAsync()
    {
        await provider.DisposeAsync();
        if (File.Exists(EmailDirectory))
        {
            File.Delete(EmailDirectory);
        }
        else
        {
            Directory.Delete(EmailDirectory, recursive: true);
        }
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
