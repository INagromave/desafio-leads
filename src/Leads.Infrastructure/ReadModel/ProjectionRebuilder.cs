using Leads.Infrastructure.EventStore;
using Leads.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.ReadModel;

/// <summary>Deletes the read model and replays every stored event into it, oldest first.</summary>
public sealed class ProjectionRebuilder(LeadsDbContext db)
{
    private const int BatchSize = 500;

    /// <returns>How many events were replayed.</returns>
    public async Task<int> RebuildAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Holding the writers' lock: no append can slip in between the delete and the replay.
        await EventStoreLock.AcquireAsync(db, cancellationToken);
        await db.LeadViews.ExecuteDeleteAsync(cancellationToken);

        var replayed = 0;
        var lastPosition = 0L;
        while (true)
        {
            var batch = await db.Events
                .AsNoTracking()
                .Where(stored => stored.Position > lastPosition)
                .OrderBy(stored => stored.Position)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (batch.Count == 0)
            {
                break;
            }

            foreach (var stored in batch)
            {
                await LeadViewProjection.ApplyAsync(db, EventSerializer.Deserialize(stored), cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
            replayed += batch.Count;
            lastPosition = batch[^1].Position;
        }

        await transaction.CommitAsync(cancellationToken);
        return replayed;
    }
}
