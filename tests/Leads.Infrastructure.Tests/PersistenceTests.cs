using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Tests;

public sealed class PersistenceTests(SqlServerFixture sql)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Accepting_persists_the_decision_and_writes_one_outbox_message_in_the_same_save()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5121931, 600m);

        await using (var scope = app.Scope())
        {
            var result = await scope.Mediator.Send(new AcceptLeadCommand(5121931), Ct);
            Assert.True(result.IsSuccess);
        }

        await using (var scope = app.Scope())
        {
            var lead = await scope.Db.Leads.SingleAsync(Ct);
            Assert.Equal(LeadStatus.Accepted, lead.Status);
            Assert.Equal(600m, lead.Price.Amount);
            Assert.Equal(540m, lead.AcceptedPrice!.Amount);
            Assert.Equal("USD", lead.AcceptedPrice.Currency);
            Assert.Equal(app.Clock.GetUtcNow(), lead.DecidedAt);

            var message = await scope.Db.OutboxMessages.SingleAsync(Ct);
            Assert.Equal(nameof(LeadAccepted), message.Type);
            Assert.Null(message.ProcessedAt);
        }
    }

    [Fact]
    public async Task Accepting_without_discount_stores_the_same_amount_in_both_prices()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5577421, 62m);

        await using (var scope = app.Scope())
        {
            await scope.Mediator.Send(new AcceptLeadCommand(5577421), Ct);
        }

        await using (var scope = app.Scope())
        {
            var lead = await scope.Db.Leads.SingleAsync(Ct);
            Assert.Equal(62m, lead.Price.Amount);
            Assert.Equal(62m, lead.AcceptedPrice!.Amount);
        }
    }

    [Fact]
    public async Task Two_concurrent_decisions_on_the_same_lead_cannot_both_win()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5141895, 26m);

        await using var first = app.Scope();
        await using var second = app.Scope();
        var leadInFirst = await first.Get<ILeadRepository>().GetByIdAsync(new LeadId(5141895), Ct);
        var leadInSecond = await second.Get<ILeadRepository>().GetByIdAsync(new LeadId(5141895), Ct);

        leadInFirst!.Accept(app.Clock.GetUtcNow());
        leadInSecond!.Decline(app.Clock.GetUtcNow());
        await first.Get<IUnitOfWork>().SaveChangesAsync(Ct);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => second.Get<IUnitOfWork>().SaveChangesAsync(Ct));

        await using var check = app.Scope();
        Assert.Equal(LeadStatus.Accepted, (await check.Db.Leads.SingleAsync(Ct)).Status);
        Assert.Equal(1, await check.Db.OutboxMessages.CountAsync(Ct));
    }

    [Fact]
    public async Task Queries_split_leads_by_tab_newest_first_and_hide_contact_details_until_accepted()
    {
        await using var app = await sql.CreateAppAsync();
        var now = app.Clock.GetUtcNow();
        await app.AddLeadAsync(1, 62m, now.AddDays(-3));
        await app.AddLeadAsync(2, 49m, now.AddDays(-1));
        await app.AddLeadAsync(3, 750m, now.AddDays(-2));
        await app.AddLeadAsync(4, 30m, now.AddDays(-4));

        await using (var scope = app.Scope())
        {
            await scope.Mediator.Send(new AcceptLeadCommand(3), Ct);
            await scope.Mediator.Send(new DeclineLeadCommand(4), Ct);
        }

        await using (var scope = app.Scope())
        {
            var invited = (await scope.Mediator.Send(new GetInvitedLeadsQuery(), Ct)).Value;
            var accepted = (await scope.Mediator.Send(new GetAcceptedLeadsQuery(), Ct)).Value;

            Assert.Equal([2, 1], invited.Select(lead => lead.Id));
            Assert.Equal("Chris", invited[0].ContactFirstName);
            Assert.Equal(49m, invited[0].Price);

            var only = Assert.Single(accepted);
            Assert.Equal(3, only.Id);
            Assert.Equal("Chris Sanderson", only.ContactFullName);
            Assert.Equal("04987654321", only.ContactPhoneNumber);
            Assert.Equal("another.fake@hipmail.com", only.ContactEmail);
            Assert.Equal(675m, only.Price);
        }
    }

    [Fact]
    public async Task Initializer_seeds_the_sample_leads_once_without_outbox_messages()
    {
        await using var app = await sql.CreateAppAsync(seed: true);
        await using var scope = app.Scope();

        await Infrastructure.Persistence.DatabaseInitializer.InitializeAsync(scope.Get<IServiceProvider>(), Ct);

        var invited = (await scope.Mediator.Send(new GetInvitedLeadsQuery(), Ct)).Value;
        var accepted = (await scope.Mediator.Send(new GetAcceptedLeadsQuery(), Ct)).Value;
        Assert.Equal([5577421, 5588872, 5600123], invited.Select(lead => lead.Id));
        Assert.Equal([5141895, 5121931], accepted.Select(lead => lead.Id));
        Assert.Equal("Pete", accepted[0].ContactFullName);
        Assert.Equal(0, await scope.Db.OutboxMessages.CountAsync(Ct));
    }
}
