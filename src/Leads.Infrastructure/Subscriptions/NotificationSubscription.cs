using System.Diagnostics.CodeAnalysis;
using Leads.Application.Abstractions;
using Leads.Infrastructure.EventStore;
using Leads.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Leads.Infrastructure.Subscriptions;

/// <summary>
/// Reads the event store after its checkpoint and publishes each event through MediatR (the sales
/// e-mail handler listens to LeadAccepted). Delivery is at least once, in order: the checkpoint only
/// moves after a successful publish, and a failure stops the round so the event is retried first,
/// after a growing delay. An event that keeps failing is parked, to be sent by RetryParkedAsync.
/// </summary>
internal sealed partial class NotificationSubscription(
    LeadsDbContext db,
    IPublisher publisher,
    TimeProvider clock,
    IOptions<SubscriptionOptions> options,
    ILogger<NotificationSubscription> logger)
{
    public const string Name = "notifications";

    private const int MaxErrorLength = 2000;

    /// <returns>How many events were handled (delivered or parked) in this round.</returns>
    public async Task<int> CatchUpAsync(CancellationToken cancellationToken)
    {
        await EnsureCheckpointAsync(db, startAt: 0, cancellationToken);

        var handled = 0;
        while (handled < options.Value.BatchSize && await HandleNextAsync(cancellationToken))
        {
            handled++;
        }

        return handled;
    }

    /// <summary>
    /// One event, one transaction: an interruption repeats at most the event being delivered, and
    /// the checkpoint is locked for a single delivery.
    /// </summary>
    /// <returns>False when there is nothing to do now, or the event failed and will be retried.</returns>
    private async Task<bool> HandleNextAsync(CancellationToken cancellationToken)
    {
        // Another instance may have moved the checkpoint since the last event: read it afresh.
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // UPDLOCK + READPAST: if another instance is running this subscription, skip the round.
        var checkpoint = await db.Checkpoints
            .FromSql($"SELECT * FROM SubscriptionCheckpoints WITH (UPDLOCK, READPAST) WHERE Name = {Name}")
            .SingleOrDefaultAsync(cancellationToken);
        if (checkpoint is null || checkpoint.NextAttemptAt > clock.GetUtcNow())
        {
            return false;
        }

        var stored = await db.Events
            .AsNoTracking()
            .Where(candidate => candidate.Position > checkpoint.Position)
            .OrderBy(candidate => candidate.Position)
            .FirstOrDefaultAsync(cancellationToken);
        if (stored is null)
        {
            return false;
        }

        var handled = true;
        var error = await TryPublishAsync(stored, cancellationToken);
        if (error is null)
        {
            Advance(checkpoint, stored.Position);
        }
        else
        {
            checkpoint.FailedAttempts++;
            checkpoint.LastError = error;
            checkpoint.NextAttemptAt = clock.GetUtcNow() + options.Value.DelayAfter(checkpoint.FailedAttempts);
            LogDeliveryFailed(stored.Position, stored.Type, checkpoint.FailedAttempts, error);

            if (checkpoint.FailedAttempts >= options.Value.MaxAttempts)
            {
                db.ParkedEvents.Add(new ParkedEvent
                {
                    Subscription = Name,
                    Position = stored.Position,
                    Error = error,
                    ParkedAt = clock.GetUtcNow(),
                });
                LogParked(stored.Position, stored.Type);
                Advance(checkpoint, stored.Position);
            }
            else
            {
                handled = false;
            }
        }

        checkpoint.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return handled;
    }

    /// <summary>Publishes the parked events again, on request, once the cause of the failure is fixed.</summary>
    /// <returns>How many were delivered, and how many failed again and stay parked.</returns>
    public async Task<(int Delivered, int StillParked)> RetryParkedAsync(CancellationToken cancellationToken)
    {
        var parkedEvents = await db.ParkedEvents
            .Where(parked => parked.Subscription == Name)
            .OrderBy(parked => parked.Position)
            .ToListAsync(cancellationToken);

        var delivered = 0;
        foreach (var parked in parkedEvents)
        {
            var stored = await db.Events.AsNoTracking().SingleAsync(e => e.Position == parked.Position, cancellationToken);
            var error = await TryPublishAsync(stored, cancellationToken);
            if (error is null)
            {
                db.ParkedEvents.Remove(parked);
                delivered++;
            }
            else
            {
                parked.Error = error;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return (delivered, parkedEvents.Count - delivered);
    }

    /// <summary>Creates the checkpoint row if missing. A new subscription starts at <paramref name="startAt"/>.</summary>
    public static Task EnsureCheckpointAsync(LeadsDbContext db, long startAt, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO SubscriptionCheckpoints (Name, Position, FailedAttempts)
            SELECT {Name}, {startAt}, 0
            WHERE NOT EXISTS (SELECT 1 FROM SubscriptionCheckpoints WITH (UPDLOCK, HOLDLOCK) WHERE Name = {Name})
            """,
            cancellationToken);

    private static void Advance(SubscriptionCheckpoint checkpoint, long position)
    {
        checkpoint.Position = position;
        checkpoint.FailedAttempts = 0;
        checkpoint.LastError = null;
        checkpoint.NextAttemptAt = null;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Any handler failure is recorded and retried; it must not stop the subscription.")]
    private async Task<string?> TryPublishAsync(StoredEvent stored, CancellationToken cancellationToken)
    {
        try
        {
            var domainEvent = EventSerializer.Deserialize(stored);
            var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());
            var notification = (INotification)Activator.CreateInstance(notificationType, domainEvent)!;
            await publisher.Publish(notification, cancellationToken);
            return null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // A provider timeout is also an OperationCanceledException: only a shutdown may escape.
            var message = $"{exception.GetType().Name}: {exception.Message}";
            return message.Length > MaxErrorLength ? message[..MaxErrorLength] : message;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Event {Position} ({Type}) failed on attempt {Attempt}: {Error}")]
    private partial void LogDeliveryFailed(long position, string type, int attempt, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Event {Position} ({Type}) parked after the maximum attempts")]
    private partial void LogParked(long position, string type);
}
