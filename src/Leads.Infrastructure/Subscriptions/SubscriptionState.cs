namespace Leads.Infrastructure.Subscriptions;

/// <summary>How far a subscription has read the event store, and how its current event is failing.</summary>
internal sealed class SubscriptionCheckpoint
{
    public required string Name { get; init; }

    /// <summary>Position of the last event handled (delivered or parked).</summary>
    public long Position { get; set; }

    /// <summary>Failures of the event right after <see cref="Position"/>.</summary>
    public int FailedAttempts { get; set; }

    public string? LastError { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
}

/// <summary>An event a subscription gave up on after MaxAttempts; kept for a person to look at.</summary>
internal sealed class ParkedEvent
{
    public long Id { get; init; }

    public required string Subscription { get; init; }

    public long Position { get; init; }

    public required string Error { get; init; }

    public DateTimeOffset ParkedAt { get; init; }
}

public sealed class SubscriptionOptions
{
    public const string SectionName = "Subscriptions";

    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(2);

    public int BatchSize { get; set; } = 100;

    /// <summary>After this many failures an event is parked so the ones after it are not blocked.</summary>
    public int MaxAttempts { get; set; } = 5;
}
