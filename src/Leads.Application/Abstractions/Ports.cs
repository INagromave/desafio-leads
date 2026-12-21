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
