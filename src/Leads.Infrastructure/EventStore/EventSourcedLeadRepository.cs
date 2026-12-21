using Leads.Application.Abstractions;
using Leads.Domain.Leads;
using Leads.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.EventStore;

internal sealed class EventSourcedLeadRepository(LeadsDbContext db, AggregateTracker tracker) : ILeadRepository
{
    public static string StreamIdFor(LeadId id) => $"lead-{id}";

    public async Task<Lead?> GetByIdAsync(LeadId id, CancellationToken cancellationToken)
    {
        var streamId = StreamIdFor(id);
        if (tracker.Find<Lead>(streamId) is { } tracked)
        {
            return tracked;
        }

        var history = await db.Events
            .AsNoTracking()
            .Where(stored => stored.StreamId == streamId)
            .OrderBy(stored => stored.Version)
            .ToListAsync(cancellationToken);

        if (history.Count == 0)
        {
            return null;
        }

        var lead = Lead.FromHistory(history.Select(EventSerializer.Deserialize));
        tracker.Track(streamId, lead);
        return lead;
    }

    public void Add(Lead lead)
    {
        ArgumentNullException.ThrowIfNull(lead);

        if (lead.Version != 0)
        {
            throw new InvalidOperationException($"Lead {lead.Id} is already stored; load it instead of adding it.");
        }

        tracker.Track(StreamIdFor(lead.Id), lead);
    }
}
