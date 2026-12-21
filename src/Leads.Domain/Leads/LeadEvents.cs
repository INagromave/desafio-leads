using Leads.Domain.Abstractions;

namespace Leads.Domain.Leads;

/// <param name="OccurredAt">When the lead was created (the date shown on the card).</param>
public sealed record LeadCreated(
    LeadId LeadId,
    Contact Contact,
    Suburb Suburb,
    string Category,
    string Description,
    Money Price,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record LeadAccepted(
    LeadId LeadId,
    Money OriginalPrice,
    Money AcceptedPrice,
    DateTimeOffset OccurredAt) : IDomainEvent
{
    public bool DiscountApplied => AcceptedPrice != OriginalPrice;
}

public sealed record LeadDeclined(LeadId LeadId, DateTimeOffset OccurredAt) : IDomainEvent;
