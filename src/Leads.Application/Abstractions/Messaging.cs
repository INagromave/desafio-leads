using Leads.Domain.Abstractions;
using MediatR;

namespace Leads.Application.Abstractions;

/// <summary>Changes state; answers only success or an expected failure.</summary>
public interface ICommand : IRequest<Result>;

public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Result>
    where TCommand : ICommand;

/// <summary>Reads state; never changes it.</summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;

/// <summary>
/// Carries a domain event through MediatR without making the domain depend on it.
/// Published by the event store subscription, after the event was stored.
/// </summary>
public sealed record DomainEventNotification<TEvent>(TEvent DomainEvent) : INotification
    where TEvent : IDomainEvent;
