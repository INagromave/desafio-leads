using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Leads.Infrastructure.Subscriptions;

/// <summary>Background loop that keeps the notification subscription caught up with the event store.</summary>
internal sealed partial class SubscriptionProcessor(
    IServiceScopeFactory scopeFactory,
    IOptions<SubscriptionOptions> options,
    ILogger<SubscriptionProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollingInterval);
        do
        {
            await CatchUpAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A transient failure (e.g. database restarting) must not kill the processor.")]
    private async Task CatchUpAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Drain everything pending (full batches mean there may be more), one scope per round.
            int handled;
            do
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var subscription = scope.ServiceProvider.GetRequiredService<NotificationSubscription>();
                handled = await subscription.CatchUpAsync(stoppingToken);
            }
            while (handled == options.Value.BatchSize);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            LogRoundFailed(exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Subscription round failed; retrying on the next tick")]
    private partial void LogRoundFailed(Exception exception);
}
