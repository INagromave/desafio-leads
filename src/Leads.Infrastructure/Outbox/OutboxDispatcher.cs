using System.Diagnostics.CodeAnalysis;
using Leads.Application.Abstractions;
using Leads.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Leads.Infrastructure.Outbox;

/// <summary>Publishes pending outbox messages through MediatR, at least once.</summary>
internal sealed partial class OutboxDispatcher(
    LeadsDbContext db,
    IPublisher publisher,
    TimeProvider clock,
    IOptions<OutboxOptions> options,
    ILogger<OutboxDispatcher> logger)
{
    private const int MaxErrorLength = 2000;

    /// <returns>How many messages were published successfully.</returns>
    public async Task<int> DispatchPendingAsync(CancellationToken cancellationToken)
    {
        var batchSize = options.Value.BatchSize;
        var maxAttempts = options.Value.MaxAttempts;

        // UPDLOCK + READPAST: several API instances can run the processor without sending twice.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var messages = await db.OutboxMessages
            .FromSql($"""
                SELECT TOP ({batchSize}) *
                FROM OutboxMessages WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE ProcessedAt IS NULL AND Attempts < {maxAttempts}
                ORDER BY OccurredAt
                """)
            .ToListAsync(cancellationToken);

        var published = 0;
        foreach (var message in messages)
        {
            if (await TryPublishAsync(message, cancellationToken))
            {
                published++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return published;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A failing handler must not stop the batch; the error is recorded and retried.")]
    private async Task<bool> TryPublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var domainEvent = DomainEventSerializer.Deserialize(message.Type, message.Content);
            var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());
            var notification = (INotification)Activator.CreateInstance(notificationType, domainEvent)!;

            await publisher.Publish(notification, cancellationToken);

            message.ProcessedAt = clock.GetUtcNow();
            message.LastError = null;
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            message.Attempts++;
            message.LastError = exception.Message.Length > MaxErrorLength
                ? exception.Message[..MaxErrorLength]
                : exception.Message;
            LogPublishFailed(exception, message.Id, message.Type, message.Attempts);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {MessageId} ({Type}) failed on attempt {Attempt}")]
    private partial void LogPublishFailed(Exception exception, Guid messageId, string type, int attempt);
}
