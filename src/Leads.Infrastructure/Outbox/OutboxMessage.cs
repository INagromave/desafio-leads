namespace Leads.Infrastructure.Outbox;

/// <summary>A domain event saved in the same transaction as the change that raised it.</summary>
internal sealed class OutboxMessage
{
    public Guid Id { get; init; }

    /// <summary>Event type name, resolved against a closed list (never loaded by reflection from input).</summary>
    public required string Type { get; init; }

    public required string Content { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }
}
