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

public sealed record GetInvitedLeadsQuery : IQuery<IReadOnlyList<InvitedLeadResponse>>;

public sealed record GetAcceptedLeadsQuery : IQuery<IReadOnlyList<AcceptedLeadResponse>>;

internal sealed class GetInvitedLeadsQueryHandler(ILeadQueries queries)
    : IQueryHandler<GetInvitedLeadsQuery, IReadOnlyList<InvitedLeadResponse>>
{
    public async Task<Result<IReadOnlyList<InvitedLeadResponse>>> Handle(
        GetInvitedLeadsQuery query,
        CancellationToken cancellationToken) =>
        Result.Success(await queries.ListInvitedAsync(cancellationToken));
}

internal sealed class GetAcceptedLeadsQueryHandler(ILeadQueries queries)
    : IQueryHandler<GetAcceptedLeadsQuery, IReadOnlyList<AcceptedLeadResponse>>
{
    public async Task<Result<IReadOnlyList<AcceptedLeadResponse>>> Handle(
        GetAcceptedLeadsQuery query,
        CancellationToken cancellationToken) =>
        Result.Success(await queries.ListAcceptedAsync(cancellationToken));
}
