using Leads.Application.Features.Leads;
using Leads.Domain.Leads;

namespace Leads.Application.Abstractions;

/// <summary>Write side: loads and tracks the Lead aggregate.</summary>
public interface ILeadRepository
{
    Task<Lead?> GetByIdAsync(LeadId id, CancellationToken cancellationToken);
}

/// <summary>Commits the tracked changes, and the domain events raised by them, atomically.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Read side: projections shaped for each tab, without loading aggregates.</summary>
public interface ILeadQueries
{
    Task<IReadOnlyList<InvitedLeadResponse>> ListInvitedAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<AcceptedLeadResponse>> ListAcceptedAsync(CancellationToken cancellationToken);
}

/// <param name="MessageId">Stable per business fact, so a redelivered message can be recognized.</param>
public sealed record EmailMessage(string MessageId, string To, string Subject, string Body);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
