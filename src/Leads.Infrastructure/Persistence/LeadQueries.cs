using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Persistence;

/// <summary>Read side: projects the LeadView rows straight to the responses, without tracking.</summary>
internal sealed class LeadQueries(LeadsDbContext db) : ILeadQueries
{
    public async Task<IReadOnlyList<InvitedLeadResponse>> ListInvitedAsync(CancellationToken cancellationToken) =>
        await db.LeadViews
            .AsNoTracking()
            .Where(lead => lead.Status == nameof(LeadStatus.New))
            .OrderByDescending(lead => lead.CreatedAt)
            .Select(lead => new InvitedLeadResponse(
                lead.Id,
                lead.ContactFirstName,
                lead.CreatedAt,
                lead.SuburbName,
                lead.SuburbPostcode,
                lead.Category,
                lead.Description,
                lead.PriceAmount,
                lead.PriceCurrency))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AcceptedLeadResponse>> ListAcceptedAsync(CancellationToken cancellationToken) =>
        await db.LeadViews
            .AsNoTracking()
            .Where(lead => lead.Status == nameof(LeadStatus.Accepted))
            .OrderByDescending(lead => lead.CreatedAt)
            .Select(lead => new AcceptedLeadResponse(
                lead.Id,
                lead.ContactLastName == null ? lead.ContactFirstName : lead.ContactFirstName + " " + lead.ContactLastName,
                lead.ContactPhoneNumber,
                lead.ContactEmail,
                lead.CreatedAt,
                lead.SuburbName,
                lead.SuburbPostcode,
                lead.Category,
                lead.Description,
                lead.AcceptedPriceAmount!.Value,
                lead.AcceptedPriceCurrency!))
            .ToListAsync(cancellationToken);
}
