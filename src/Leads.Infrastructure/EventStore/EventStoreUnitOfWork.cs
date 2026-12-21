using Leads.Application.Abstractions;
using Leads.Infrastructure.Persistence;
using Leads.Infrastructure.ReadModel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.EventStore;

/// <summary>
/// Appends the new events of every tracked aggregate and runs the inline projection, in one
/// transaction: the read model is never behind (or ahead of) the events.
/// </summary>
internal sealed class EventStoreUnitOfWork(LeadsDbContext db, AggregateTracker tracker, TimeProvider clock) : IUnitOfWork
{
    private const int UniqueIndexViolation = 2601;
    private const int PrimaryKeyViolation = 2627;

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        var pending = tracker.WithPendingEvents();
        if (pending.Count == 0)
        {
            return;
        }

        var storedAt = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await EventStoreLock.AcquireAsync(db, cancellationToken);

        foreach (var (streamId, aggregate) in pending)
        {
            var version = aggregate.Version;
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                var (type, payload) = EventSerializer.Serialize(domainEvent);
                db.Events.Add(new StoredEvent
                {
                    StreamId = streamId,
                    Version = ++version,
                    Type = type,
                    Payload = payload,
                    OccurredAt = domainEvent.OccurredAt,
                    StoredAt = storedAt,
                });

                await LeadViewProjection.ApplyAsync(db, domainEvent, cancellationToken);
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException
        {
            Number: UniqueIndexViolation or PrimaryKeyViolation,
        })
        {
            // Someone appended to the same stream (same version) after we loaded it.
            throw new ConcurrencyConflictException("The lead was changed by someone else. Reload and try again.", exception);
        }

        await transaction.CommitAsync(cancellationToken);

        foreach (var (_, aggregate) in pending)
        {
            aggregate.MarkEventsAsCommitted();
        }
    }
}
