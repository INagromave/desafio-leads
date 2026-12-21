using Leads.Domain.Abstractions;

namespace Leads.Infrastructure.EventStore;

/// <summary>
/// Identity map of the aggregates loaded or added in one unit of work (one request): the same
/// stream always yields the same instance, and the unit of work knows what to append.
/// </summary>
internal sealed class AggregateTracker
{
    private readonly Dictionary<string, IEventSourced> _tracked = new(StringComparer.Ordinal);

    public void Track(string streamId, IEventSourced aggregate)
    {
        if (_tracked.TryGetValue(streamId, out var existing) && !ReferenceEquals(existing, aggregate))
        {
            throw new InvalidOperationException($"Stream '{streamId}' is already tracked by another instance.");
        }

        _tracked[streamId] = aggregate;
    }

    public TAggregate? Find<TAggregate>(string streamId)
        where TAggregate : class, IEventSourced =>
        _tracked.GetValueOrDefault(streamId) as TAggregate;

    public IReadOnlyList<(string StreamId, IEventSourced Aggregate)> WithPendingEvents() =>
        [.. _tracked.Where(pair => pair.Value.DomainEvents.Count > 0).Select(pair => (pair.Key, pair.Value))];
}
