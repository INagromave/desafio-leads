using Leads.Domain.Abstractions;

namespace Leads.Domain.Leads;

public sealed record LeadAccepted(
    LeadId LeadId,
    Money OriginalPrice,
    Money AcceptedPrice,
    DateTimeOffset OccurredAt) : IDomainEvent
{
    public bool DiscountApplied => AcceptedPrice != OriginalPrice;
}

public sealed record LeadDeclined(LeadId LeadId, DateTimeOffset OccurredAt) : IDomainEvent;
