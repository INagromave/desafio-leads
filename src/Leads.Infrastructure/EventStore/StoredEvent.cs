namespace Leads.Infrastructure.EventStore;

/// <summary>One row of the append-only event store: the source of truth for every aggregate.</summary>
internal sealed class StoredEvent
{
    /// <summary>Global, gap-tolerant order of all events (identity). Subscriptions checkpoint on it.</summary>
    public long Position { get; init; }

    /// <summary>The aggregate's stream, e.g. "lead-5577421".</summary>
    public required string StreamId { get; init; }

    /// <summary>1-based position inside the stream; unique per stream (optimistic concurrency).</summary>
    public int Version { get; init; }

    /// <summary>Event type name, resolved against a closed list when read.</summary>
    public required string Type { get; init; }

    public required string Payload { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public DateTimeOffset StoredAt { get; init; }
}
