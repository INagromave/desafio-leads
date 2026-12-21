using Leads.Domain.Abstractions;

namespace Leads.Domain.Leads;

public sealed class Lead : AggregateRoot<LeadId>
{
    // Used by EF Core when materializing.
    private Lead()
    {
    }

    private Lead(
        LeadId id,
        Contact contact,
        Suburb suburb,
        string category,
        string description,
        Money price,
        DateTimeOffset createdAt)
    {
        Id = id;
        Contact = contact;
        Suburb = suburb;
        Category = category;
        Description = description;
        Price = price;
        CreatedAt = createdAt;
        Status = LeadStatus.New;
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

        return new Lead(id, contact, suburb, category.Trim(), description.Trim(), price, createdAt);
    }

    public Result Accept(DateTimeOffset now)
    {
        if (Status != LeadStatus.New)
        {
            return LeadErrors.NotPending(Id, Status);
        }

        AcceptedPrice = LeadPricing.PriceOnAcceptance(Price);
        Status = LeadStatus.Accepted;
        DecidedAt = now;

        Raise(new LeadAccepted(Id, Price, AcceptedPrice, now));
        return Result.Success();
    }

    public Result Decline(DateTimeOffset now)
    {
        if (Status != LeadStatus.New)
        {
            return LeadErrors.NotPending(Id, Status);
        }

        Status = LeadStatus.Declined;
        DecidedAt = now;

        Raise(new LeadDeclined(Id, now));
        return Result.Success();
    }
}
