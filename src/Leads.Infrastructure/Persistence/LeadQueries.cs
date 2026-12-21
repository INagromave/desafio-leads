using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Domain.Leads;
using Leads.Infrastructure.ReadModel;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Persistence;

/// <summary>Read side: projects the LeadView rows straight to the responses, without tracking.</summary>
internal sealed class LeadQueries(LeadsDbContext db) : ILeadQueries
{
    public async Task<Page<InvitedLeadResponse>> ListInvitedAsync(
        LeadCursor? after,
        int limit,
        CancellationToken cancellationToken)
    {
        var rows = await RowsAfter(nameof(LeadStatus.New), after, limit)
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

        return ToPage(rows, limit, lead => new LeadCursor(lead.CreatedAt, lead.Id));
    }

    public async Task<Page<AcceptedLeadResponse>> ListAcceptedAsync(
        LeadCursor? after,
        int limit,
        CancellationToken cancellationToken)
    {
        var rows = await RowsAfter(nameof(LeadStatus.Accepted), after, limit)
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

        return ToPage(rows, limit, lead => new LeadCursor(lead.CreatedAt, lead.Id));
    }

    // Reads one row past the limit, to know whether there is a next page. Served by the
    // (Status, CreatedAt) index, which also carries the clustered key (Id).
    private IQueryable<LeadView> RowsAfter(string status, LeadCursor? after, int limit)
    {
        var leads = db.LeadViews.AsNoTracking().Where(lead => lead.Status == status);
        if (after is { } last)
        {
            leads = leads.Where(lead =>
                lead.CreatedAt <= last.CreatedAt && (lead.CreatedAt < last.CreatedAt || lead.Id < last.Id));
        }

        return leads
            .OrderByDescending(lead => lead.CreatedAt)
            .ThenByDescending(lead => lead.Id)
            .Take(limit + 1);
    }

    private static Page<T> ToPage<T>(List<T> rows, int limit, Func<T, LeadCursor> cursorOf)
    {
        if (rows.Count <= limit)
        {
            return new Page<T>(rows, NextCursor: null);
        }

        rows.RemoveAt(limit);
        return new Page<T>(rows, cursorOf(rows[^1]).ToString());
    }
}
