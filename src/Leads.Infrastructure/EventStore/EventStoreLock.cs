using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.EventStore;

/// <summary>
/// Serializes writers of the event store (appends and projection rebuilds) inside their
/// transaction. With one writer at a time, identity positions are committed in increasing order,
/// so a subscription reading "Position &gt; checkpoint" can never skip a late-committing event.
/// </summary>
internal static class EventStoreLock
{
    public static Task AcquireAsync(DbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync(
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = N'Leads.EventStore',
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = 15000;
            IF @result < 0
                THROW 50001, N'Timed out waiting for the event store lock.', 1;
            """,
            cancellationToken);
}
