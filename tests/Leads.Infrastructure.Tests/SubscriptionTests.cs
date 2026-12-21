using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Infrastructure.Subscriptions;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Tests;

public sealed class SubscriptionTests(SqlServerFixture sql)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_accepted_lead_is_emailed_to_sales_exactly_once()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5600123, 750m);
        await Decide(app, new AcceptLeadCommand(5600123));

        Assert.Equal(2, await app.RunNotificationsAsync()); // LeadCreated + LeadAccepted
        Assert.Equal(0, await app.RunNotificationsAsync());

        var file = Assert.Single(app.Emails());
        Assert.Equal("lead-5600123-accepted.txt", Path.GetFileName(file));
        var email = await File.ReadAllTextAsync(file, Ct);
        Assert.StartsWith("To: vendas@test.com", email, StringComparison.Ordinal);
        Assert.Contains("USD 675.00 (offered at USD 750.00, 10% discount applied)", email, StringComparison.Ordinal);

        var checkpoint = await app.CheckpointAsync();
        Assert.Equal(0, checkpoint.FailedAttempts);
        await using var scope = app.Scope();
        Assert.Equal(await scope.Db.Events.MaxAsync(e => e.Position, Ct), checkpoint.Position);
    }

    [Fact]
    public async Task Declining_sends_no_email()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5588872, 49m);
        await Decide(app, new DeclineLeadCommand(5588872));

        Assert.Equal(2, await app.RunNotificationsAsync());
        Assert.Empty(app.Emails());
    }

    [Fact]
    public async Task A_failing_delivery_holds_the_checkpoint_and_succeeds_on_a_later_round()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5577421, 62m);
        Assert.Equal(1, await app.RunNotificationsAsync());
        await Decide(app, new AcceptLeadCommand(5577421));

        app.BreakEmail(broken: true);
        Assert.Equal(0, await app.RunNotificationsAsync());
        var failing = await app.CheckpointAsync();
        Assert.Equal(1, failing.FailedAttempts);
        Assert.Contains("IOException", failing.LastError, StringComparison.Ordinal);

        app.BreakEmail(broken: false);
        Assert.Equal(0, await app.RunNotificationsAsync()); // still waiting: not tried again yet
        Assert.Equal(1, (await app.CheckpointAsync()).FailedAttempts);

        app.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, await app.RunNotificationsAsync());
        Assert.Single(app.Emails());
        var recovered = await app.CheckpointAsync();
        Assert.Null(recovered.LastError);
        Assert.Null(recovered.NextAttemptAt);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(8, 256)]
    [InlineData(9, 300)]
    [InlineData(5000, 300)]
    public void The_retry_delay_doubles_up_to_a_ceiling(int failedAttempts, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), new SubscriptionOptions().DelayAfter(failedAttempts));

    [Fact]
    public async Task A_provider_timeout_is_a_failed_attempt_not_a_shutdown()
    {
        await using var app = await sql.CreateAppAsync(emailSender: new TimingOutEmailSender());
        await app.AddLeadAsync(5577421, 62m);
        await Decide(app, new AcceptLeadCommand(5577421));

        Assert.Equal(1, await app.RunNotificationsAsync()); // LeadCreated; then the e-mail times out

        var checkpoint = await app.CheckpointAsync();
        Assert.Equal(1, checkpoint.FailedAttempts);
        Assert.Contains("TaskCanceledException", checkpoint.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_interrupted_round_does_not_send_again_what_was_already_delivered()
    {
        using var shutdown = new CancellationTokenSource();
        var emails = new ShutdownOnSecondEmailSender(shutdown);
        await using var app = await sql.CreateAppAsync(emailSender: emails);
        await app.AddLeadAsync(5577421, 62m);
        await app.AddLeadAsync(5600123, 750m);
        await Decide(app, new AcceptLeadCommand(5577421));
        await Decide(app, new AcceptLeadCommand(5600123));

        await using (var scope = app.Scope())
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => scope.Get<NotificationSubscription>().CatchUpAsync(shutdown.Token));
        }

        Assert.Equal(1, await app.RunNotificationsAsync()); // only the interrupted one
        Assert.Equal(["lead-5577421-accepted", "lead-5600123-accepted"], emails.Sent);
    }

    [Fact]
    public async Task An_event_failing_max_attempts_is_parked_and_stops_blocking_the_next_ones()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5577421, 62m);
        await app.AddLeadAsync(5600123, 750m);
        Assert.Equal(2, await app.RunNotificationsAsync());
        await Decide(app, new AcceptLeadCommand(5577421));

        app.BreakEmail(broken: true);
        for (var round = 1; round <= 3; round++) // Subscriptions:MaxAttempts = 3 in the fixture
        {
            Assert.Equal(round == 3 ? 1 : 0, await app.RunNotificationsAsync());
            app.Clock.Advance(TimeSpan.FromMinutes(5));
        }

        await using (var scope = app.Scope())
        {
            var parked = await scope.Db.ParkedEvents.SingleAsync(Ct);
            Assert.Equal("notifications", parked.Subscription);
            Assert.Contains("IOException", parked.Error, StringComparison.Ordinal);
        }

        Assert.Equal((0, 1), await app.RetryParkedAsync()); // still broken: stays parked

        app.BreakEmail(broken: false);
        await Decide(app, new AcceptLeadCommand(5600123));
        Assert.Equal(1, await app.RunNotificationsAsync());
        Assert.Equal(["lead-5600123-accepted.txt"], app.Emails().Select(Path.GetFileName));

        Assert.Equal((1, 0), await app.RetryParkedAsync());
        Assert.Equal((0, 0), await app.RetryParkedAsync());
        Assert.Equal(
            ["lead-5577421-accepted.txt", "lead-5600123-accepted.txt"],
            app.Emails().Select(Path.GetFileName).Order());
    }

    private sealed class TimingOutEmailSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
            throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.");
    }

    /// <summary>The application stops while the second e-mail is being sent; later sends work.</summary>
    private sealed class ShutdownOnSecondEmailSender(CancellationTokenSource shutdown) : IEmailSender
    {
        public List<string> Sent { get; } = [];

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (Sent.Count == 1 && !shutdown.IsCancellationRequested)
            {
                await shutdown.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }

            Sent.Add(message.MessageId);
        }
    }

    private static async Task Decide(TestApp app, MediatR.IRequest<Domain.Abstractions.Result> command)
    {
        await using var scope = app.Scope();
        Assert.True((await scope.Mediator.Send(command, Ct)).IsSuccess);
    }
}
