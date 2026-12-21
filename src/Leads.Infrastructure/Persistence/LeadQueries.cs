using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Persistence;

/// <summary>Read side: projects straight to the responses, no tracking, no aggregate loading.</summary>
internal sealed class LeadQueries(LeadsDbContext db) : ILeadQueries
{
    public async Task<IReadOnlyList<InvitedLeadResponse>> ListInvitedAsync(CancellationToken cancellationToken) =>
        await db.Leads
            .AsNoTracking()
            .Where(lead => lead.Status == LeadStatus.New)
            .OrderByDescending(lead => lead.CreatedAt)
            .Select(lead => new InvitedLeadResponse(
                lead.Id.Value,
                lead.Contact.FirstName,
                lead.CreatedAt,
                lead.Suburb.Name,
                lead.Suburb.Postcode,
                lead.Category,
                lead.Description,
                lead.Price.Amount,
                lead.Price.Currency))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AcceptedLeadResponse>> ListAcceptedAsync(CancellationToken cancellationToken) =>
        await db.Leads
            .AsNoTracking()
            .Where(lead => lead.Status == LeadStatus.Accepted)
            .OrderByDescending(lead => lead.CreatedAt)
            .Select(lead => new AcceptedLeadResponse(
                lead.Id.Value,
                lead.Contact.FirstName + (lead.Contact.LastName == null ? "" : " " + lead.Contact.LastName),
                lead.Contact.PhoneNumber,
                lead.Contact.Email,
                lead.CreatedAt,
                lead.Suburb.Name,
                lead.Suburb.Postcode,
                lead.Category,
                lead.Description,
                lead.AcceptedPrice!.Amount,
                lead.AcceptedPrice.Currency))
            .ToListAsync(cancellationToken);
}
