using Leads.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Subscriptions;

/// <summary>Health query: a parked event is a notification nobody received, waiting for `retry-parked`.</summary>
public static class ParkedEventsHealth
{
    public static async Task<bool> NoneParkedAsync(LeadsDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return !await db.ParkedEvents.AnyAsync(cancellationToken);
    }
}
