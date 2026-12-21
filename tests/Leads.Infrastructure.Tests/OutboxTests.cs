using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Domain.Leads;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Tests;

public sealed class OutboxTests(SqlServerFixture sql)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Dispatch_sends_the_sales_email_once_and_marks_the_message_processed()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5600123, 750m);
        await using (var scope = app.Scope())
        {
            await scope.Mediator.Send(new AcceptLeadCommand(5600123), Ct);
        }

        Assert.Equal(1, await app.DispatchOutboxAsync());
        Assert.Equal(0, await app.DispatchOutboxAsync());

        var file = Assert.Single(Directory.GetFiles(app.EmailDirectory));
        Assert.Equal("lead-5600123-accepted.txt", Path.GetFileName(file));
        var email = await File.ReadAllTextAsync(file, Ct);
        Assert.StartsWith("To: vendas@test.com", email, StringComparison.Ordinal);
        Assert.Contains("USD 675.00 (offered at USD 750.00, 10% discount applied)", email, StringComparison.Ordinal);

        await using var check = app.Scope();
        var message = await check.Db.OutboxMessages.SingleAsync(Ct);
        Assert.Equal(app.Clock.GetUtcNow(), message.ProcessedAt);
        Assert.Equal(0, message.Attempts);
    }

    [Fact]
    public async Task Declining_publishes_no_email()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5588872, 49m);
        await using (var scope = app.Scope())
        {
            await scope.Mediator.Send(new DeclineLeadCommand(5588872), Ct);
        }

        Assert.Equal(1, await app.DispatchOutboxAsync());
        Assert.Empty(Directory.GetFiles(app.EmailDirectory));
    }

    [Fact]
    public async Task A_failing_message_is_retried_until_max_attempts_then_left_for_a_person()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5577421, 62m);
        await using (var scope = app.Scope())
        {
            await scope.Mediator.Send(new AcceptLeadCommand(5577421), Ct);

            // The handler needs the lead; deleting it makes every delivery fail.
            await scope.Db.Leads.ExecuteDeleteAsync(Ct);
        }

        for (var round = 0; round < 5; round++)
        {
            Assert.Equal(0, await app.DispatchOutboxAsync());
        }

        await using var check = app.Scope();
        var message = await check.Db.OutboxMessages.SingleAsync(Ct);
        Assert.Null(message.ProcessedAt);
        Assert.Equal(3, message.Attempts); // Outbox:MaxAttempts in the fixture
        Assert.Contains("does not exist", message.LastError, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(app.EmailDirectory));
    }

    [Fact]
    public async Task Stored_events_round_trip_with_their_value_objects()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5121931, 500.01m);
        await using (var scope = app.Scope())
        {
            await scope.Mediator.Send(new AcceptLeadCommand(5121931), Ct);
        }

        var captured = new List<LeadAccepted>();
        await using var dispatchScope = app.Scope();
        var publisher = new CapturingPublisher(captured);
        var dispatcher = new Outbox.OutboxDispatcher(
            dispatchScope.Db,
            publisher,
            app.Clock,
            dispatchScope.Get<Microsoft.Extensions.Options.IOptions<Outbox.OutboxOptions>>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Outbox.OutboxDispatcher>.Instance);

        await dispatcher.DispatchPendingAsync(Ct);

        var accepted = Assert.Single(captured);
        Assert.Equal(new LeadId(5121931), accepted.LeadId);
        Assert.Equal(500.01m, accepted.OriginalPrice.Amount);
        Assert.Equal(450.01m, accepted.AcceptedPrice.Amount);
        Assert.Equal(app.Clock.GetUtcNow(), accepted.OccurredAt);
    }

    private sealed class CapturingPublisher(List<LeadAccepted> captured) : IPublisher
    {
        public Task Publish(object notification, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification
        {
            if (notification is DomainEventNotification<LeadAccepted> accepted)
            {
                captured.Add(accepted.DomainEvent);
            }

            return Task.CompletedTask;
        }
    }
}
