using Leads.Infrastructure.EventStore;
using Leads.Infrastructure.ReadModel;
using Leads.Infrastructure.Subscriptions;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Persistence;

/// <summary>
/// One database, three roles: the event store (source of truth), the read model it projects to,
/// and the subscriptions' bookkeeping. Aggregates are never mapped as tables.
/// </summary>
public sealed class LeadsDbContext(DbContextOptions<LeadsDbContext> options) : DbContext(options)
{
    internal DbSet<StoredEvent> Events => Set<StoredEvent>();

    internal DbSet<LeadView> LeadViews => Set<LeadView>();

    internal DbSet<SubscriptionCheckpoint> Checkpoints => Set<SubscriptionCheckpoint>();

    internal DbSet<ParkedEvent> ParkedEvents => Set<ParkedEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LeadsDbContext).Assembly);
}
