using Leads.Application.Features.Leads;
using Leads.Domain.Leads;

namespace Leads.Application.Abstractions;

/// <summary>Write side: loads the Lead aggregate from its events and tracks it for the unit of work.</summary>
public interface ILeadRepository
{
    Task<Lead?> GetByIdAsync(LeadId id, CancellationToken cancellationToken);

    /// <summary>Tracks a new lead; its LeadCreated event is stored on the next save.</summary>
    void Add(Lead lead);
}

/// <summary>Appends the new events of the tracked aggregates, and updates the read model, atomically.</summary>
public interface IUnitOfWork
{
    /// <exception cref="ConcurrencyConflictException">Someone else changed the same aggregate first.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Optimistic concurrency lost: the aggregate changed between load and save (e.g. two clicks on
/// Accept in different tabs). Surfaces as 409, like a business conflict.
/// </summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
    {
    }

    public ConcurrencyConflictException(string message) : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

/// <summary>Read side: one page of a tab, newest first, without loading aggregates.</summary>
public interface ILeadQueries
{
    Task<Page<InvitedLeadResponse>> ListInvitedAsync(LeadCursor? after, int limit, CancellationToken cancellationToken);

    Task<Page<AcceptedLeadResponse>> ListAcceptedAsync(LeadCursor? after, int limit, CancellationToken cancellationToken);
}

/// <param name="MessageId">Stable per business fact, so a redelivered message can be recognized.</param>
public sealed record EmailMessage(string MessageId, string To, string Subject, string Body);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
