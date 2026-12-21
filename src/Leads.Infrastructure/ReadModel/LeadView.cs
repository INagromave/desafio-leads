namespace Leads.Infrastructure.ReadModel;

/// <summary>
/// Read model row (table Leads): a flat, query-friendly projection of a lead's events. Disposable:
/// it can be deleted and rebuilt from the event store at any time.
/// </summary>
internal sealed class LeadView
{
    public int Id { get; init; }

    public required string ContactFirstName { get; init; }

    public string? ContactLastName { get; init; }

    public required string ContactPhoneNumber { get; init; }

    public required string ContactEmail { get; init; }

    public required string SuburbName { get; init; }

    public required string SuburbPostcode { get; init; }

    public required string Category { get; init; }

    public required string Description { get; init; }

    public decimal PriceAmount { get; init; }

    public required string PriceCurrency { get; init; }

    public decimal? AcceptedPriceAmount { get; set; }

    public string? AcceptedPriceCurrency { get; set; }

    public required string Status { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? DecidedAt { get; set; }
}
