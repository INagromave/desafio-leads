namespace Leads.Domain.Abstractions;

/// <summary>A fact that happened in the domain. Events are the aggregate's source of truth.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}

/// <summary>Non-generic view used by persistence to append any aggregate's new events.</summary>
public interface IEventSourced
{
    /// <summary>How many events of this aggregate are already stored (the stream's last version).</summary>
    int Version { get; }

    /// <summary>Events raised since the aggregate was loaded, not yet stored.</summary>
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    /// <summary>Called once the new events are stored: they become part of the history.</summary>
    void MarkEventsAsCommitted();
}

/// <summary>
/// Event-sourced aggregate: every state change is an event, applied to the state when raised and
/// replayed, in order, when the aggregate is loaded.
/// </summary>
public abstract class AggregateRoot<TId> : IEventSourced
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public TId Id { get; protected set; } = default!;

    public int Version { get; private set; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void MarkEventsAsCommitted()
    {
        Version += _domainEvents.Count;
        _domainEvents.Clear();
    }

    protected void LoadFromHistory(IEnumerable<IDomainEvent> history)
    {
        ArgumentNullException.ThrowIfNull(history);

        foreach (var domainEvent in history)
        {
            Apply(domainEvent);
            Version++;
        }
    }

    protected void Raise(IDomainEvent domainEvent)
    {
        Apply(domainEvent);
        _domainEvents.Add(domainEvent);
    }

    /// <summary>Changes state from an event. Never validates: events are facts that already happened.</summary>
    protected abstract void Apply(IDomainEvent domainEvent);
}
