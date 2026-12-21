using Leads.Domain.Abstractions;
using Leads.Domain.Leads;
using Leads.Infrastructure.Persistence;

namespace Leads.Infrastructure.ReadModel;

/// <summary>Folds lead events into LeadView rows. Used inline on every append and by the rebuild.</summary>
internal static class LeadViewProjection
{
    public static async ValueTask ApplyAsync(LeadsDbContext db, IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        switch (domainEvent)
        {
            case LeadCreated created:
                db.LeadViews.Add(new LeadView
                {
                    Id = created.LeadId.Value,
                    ContactFirstName = created.Contact.FirstName,
                    ContactLastName = created.Contact.LastName,
                    ContactPhoneNumber = created.Contact.PhoneNumber,
                    ContactEmail = created.Contact.Email,
                    SuburbName = created.Suburb.Name,
                    SuburbPostcode = created.Suburb.Postcode,
                    Category = created.Category,
                    Description = created.Description,
                    PriceAmount = created.Price.Amount,
                    PriceCurrency = created.Price.Currency,
                    Status = nameof(LeadStatus.New),
                    CreatedAt = created.OccurredAt,
                });
                break;

            case LeadAccepted accepted:
                var acceptedView = await GetAsync(db, accepted.LeadId, cancellationToken);
                acceptedView.Status = nameof(LeadStatus.Accepted);
                acceptedView.AcceptedPriceAmount = accepted.AcceptedPrice.Amount;
                acceptedView.AcceptedPriceCurrency = accepted.AcceptedPrice.Currency;
                acceptedView.DecidedAt = accepted.OccurredAt;
                break;

            case LeadDeclined declined:
                var declinedView = await GetAsync(db, declined.LeadId, cancellationToken);
                declinedView.Status = nameof(LeadStatus.Declined);
                declinedView.DecidedAt = declined.OccurredAt;
                break;
        }
    }

    // FindAsync also sees rows added earlier in the same unit of work (created and accepted together).
    private static async ValueTask<LeadView> GetAsync(LeadsDbContext db, LeadId id, CancellationToken cancellationToken) =>
        await db.LeadViews.FindAsync([id.Value], cancellationToken)
        ?? throw new InvalidOperationException($"Read model row for lead {id} is missing; rebuild the projections.");
}
