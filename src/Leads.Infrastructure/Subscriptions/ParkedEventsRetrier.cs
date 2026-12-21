using Microsoft.Extensions.DependencyInjection;

namespace Leads.Infrastructure.Subscriptions;

/// <summary>Entry point of the `retry-parked` command.</summary>
public static class ParkedEventsRetrier
{
    /// <returns>How many events were delivered, and how many failed again and stay parked.</returns>
    public static async Task<(int Delivered, int StillParked)> RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NotificationSubscription>().RetryParkedAsync(cancellationToken);
    }
}
