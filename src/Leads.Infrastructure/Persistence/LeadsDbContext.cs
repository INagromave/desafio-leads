using Leads.Application.Abstractions;
using Leads.Domain.Leads;
using Leads.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Persistence;

public sealed class LeadsDbContext(DbContextOptions<LeadsDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Lead> Leads => Set<Lead>();

    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    async Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConcurrencyConflictException("The lead was changed by someone else. Reload and try again.", exception);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LeadsDbContext).Assembly);
}
