using Leads.Domain.Abstractions;

namespace Leads.Domain.Leads;

public sealed class Lead : AggregateRoot<LeadId>
{
    private Lead()
    {
    }

    public Contact Contact { get; private set; } = null!;

    public Suburb Suburb { get; private set; } = null!;

    public string Category { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    /// <summary>The invitation price, as offered. Never changes.</summary>
    public Money Price { get; private set; } = null!;

    /// <summary>The price charged, set on acceptance (discounted when the pricing rule applies).</summary>
    public Money? AcceptedPrice { get; private set; }

    public LeadStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the lead left the New status, either way.</summary>
    public DateTimeOffset? DecidedAt { get; private set; }

    public static Result<Lead> Create(
        LeadId id,
        Contact contact,
        Suburb suburb,
        string category,
        string description,
        Money price,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(suburb);
        ArgumentNullException.ThrowIfNull(price);

        if (string.IsNullOrWhiteSpace(category))
        {
            return LeadErrors.CategoryRequired;
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            return LeadErrors.DescriptionRequired;
        }

        var lead = new Lead();
        lead.Raise(new LeadCreated(id, contact, suburb, category.Trim(), description.Trim(), price, createdAt));
        return lead;
    }

    /// <summary>Rebuilds a lead from its stored events, oldest first.</summary>
    public static Lead FromHistory(IEnumerable<IDomainEvent> history)
    {
        var lead = new Lead();
        lead.LoadFromHistory(history);
        return lead.Version > 0
            ? lead
            : throw new ArgumentException("A lead needs at least its LeadCreated event.", nameof(history));
    }

    public Result Accept(DateTimeOffset now)
    {
        if (Status != LeadStatus.New)
        {
            return LeadErrors.NotPending(Id, Status);
        }

        Raise(new LeadAccepted(Id, Price, LeadPricing.PriceOnAcceptance(Price), now));
        return Result.Success();
    }

    public Result Decline(DateTimeOffset now)
    {
        if (Status != LeadStatus.New)
        {
            return LeadErrors.NotPending(Id, Status);
        }

        Raise(new LeadDeclined(Id, now));
        return Result.Success();
    }

    protected override void Apply(IDomainEvent domainEvent)
    {
        switch (domainEvent)
        {
            case LeadCreated created:
                Id = created.LeadId;
                Contact = created.Contact;
                Suburb = created.Suburb;
                Category = created.Category;
                Description = created.Description;
                Price = created.Price;
                CreatedAt = created.OccurredAt;
                Status = LeadStatus.New;
                break;

            case LeadAccepted accepted:
                AcceptedPrice = accepted.AcceptedPrice;
                Status = LeadStatus.Accepted;
                DecidedAt = accepted.OccurredAt;
                break;

            case LeadDeclined declined:
                Status = LeadStatus.Declined;
                DecidedAt = declined.OccurredAt;
                break;

            default:
                throw new ArgumentException($"Lead cannot apply {domainEvent.GetType().Name}.", nameof(domainEvent));
        }
    }
}
