using Leads.Application.Abstractions;
using Leads.Domain.Abstractions;

namespace Leads.Application.Features.Leads;

/// <summary>
/// A lead still waiting for a decision. Contact details stay hidden until the lead is accepted,
/// so the response carries only the first name.
/// </summary>
public sealed record InvitedLeadResponse(
    int Id,
    string ContactFirstName,
    DateTimeOffset CreatedAt,
    string Suburb,
    string Postcode,
    string Category,
    string Description,
    decimal Price,
    string Currency);

/// <summary>An accepted lead, with full contact details and the price actually charged.</summary>
public sealed record AcceptedLeadResponse(
    int Id,
    string ContactFullName,
    string ContactPhoneNumber,
    string ContactEmail,
    DateTimeOffset CreatedAt,
    string Suburb,
    string Postcode,
    string Category,
    string Description,
    decimal Price,
    string Currency);

public sealed record GetInvitedLeadsQuery(string? Cursor = null, int Limit = IPagedQuery.DefaultLimit)
    : IQuery<Page<InvitedLeadResponse>>, IPagedQuery;

public sealed record GetAcceptedLeadsQuery(string? Cursor = null, int Limit = IPagedQuery.DefaultLimit)
    : IQuery<Page<AcceptedLeadResponse>>, IPagedQuery;

internal sealed class GetInvitedLeadsQueryValidator : PagedQueryValidator<GetInvitedLeadsQuery>;

internal sealed class GetAcceptedLeadsQueryValidator : PagedQueryValidator<GetAcceptedLeadsQuery>;

internal sealed class GetInvitedLeadsQueryHandler(ILeadQueries queries)
    : IQueryHandler<GetInvitedLeadsQuery, Page<InvitedLeadResponse>>
{
    public async Task<Result<Page<InvitedLeadResponse>>> Handle(
        GetInvitedLeadsQuery query,
        CancellationToken cancellationToken) =>
        await queries.ListInvitedAsync(LeadCursor.ParseOrNull(query.Cursor), query.Limit, cancellationToken);
}

internal sealed class GetAcceptedLeadsQueryHandler(ILeadQueries queries)
    : IQueryHandler<GetAcceptedLeadsQuery, Page<AcceptedLeadResponse>>
{
    public async Task<Result<Page<AcceptedLeadResponse>>> Handle(
        GetAcceptedLeadsQuery query,
        CancellationToken cancellationToken) =>
        await queries.ListAcceptedAsync(LeadCursor.ParseOrNull(query.Cursor), query.Limit, cancellationToken);
}
