namespace Leads.Infrastructure.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(5);

    public int BatchSize { get; set; } = 20;

    /// <summary>After this many failures a message stops being retried and waits for a person.</summary>
    public int MaxAttempts { get; set; } = 5;
}
