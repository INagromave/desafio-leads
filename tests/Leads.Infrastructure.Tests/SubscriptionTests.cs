using Leads.Application.Features.Leads;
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
        Assert.Equal(1, await app.RunNotificationsAsync());
        Assert.Single(app.Emails());
        Assert.Null((await app.CheckpointAsync()).LastError);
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
        }

        await using (var scope = app.Scope())
        {
            var parked = await scope.Db.ParkedEvents.SingleAsync(Ct);
            Assert.Equal("notifications", parked.Subscription);
            Assert.Contains("IOException", parked.Error, StringComparison.Ordinal);
        }

        app.BreakEmail(broken: false);
        await Decide(app, new AcceptLeadCommand(5600123));
        Assert.Equal(1, await app.RunNotificationsAsync());
        Assert.Equal(["lead-5600123-accepted.txt"], app.Emails().Select(Path.GetFileName));
    }

    private static async Task Decide(TestApp app, MediatR.IRequest<Domain.Abstractions.Result> command)
    {
        await using var scope = app.Scope();
        Assert.True((await scope.Mediator.Send(command, Ct)).IsSuccess);
    }
}
