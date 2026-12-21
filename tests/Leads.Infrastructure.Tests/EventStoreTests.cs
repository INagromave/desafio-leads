using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Domain.Leads;
using Leads.Infrastructure.EventStore;
using Leads.Infrastructure.ReadModel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Tests;

public sealed class EventStoreTests(SqlServerFixture sql)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Accepting_appends_to_the_lead_stream_and_projects_in_the_same_save()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5121931, 600m);

        await using (var scope = app.Scope())
        {
            Assert.True((await scope.Mediator.Send(new AcceptLeadCommand(5121931), Ct)).IsSuccess);
        }

        await using var check = app.Scope();
        var stream = await check.Db.Events.Where(e => e.StreamId == "lead-5121931").OrderBy(e => e.Version).ToListAsync(Ct);
        Assert.Equal([(1, nameof(LeadCreated)), (2, nameof(LeadAccepted))], stream.Select(e => (e.Version, e.Type)));
        Assert.Equal(app.Clock.GetUtcNow(), stream[1].OccurredAt);

        var view = await check.Db.LeadViews.SingleAsync(Ct);
        Assert.Equal("Accepted", view.Status);
        Assert.Equal(600m, view.PriceAmount);
        Assert.Equal(540m, view.AcceptedPriceAmount);
    }

    [Fact]
    public async Task The_repository_rebuilds_the_lead_from_its_stream()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5121931, 500.01m);
        await using (var scope = app.Scope())
        {
            await scope.Mediator.Send(new AcceptLeadCommand(5121931), Ct);
        }

        await using var check = app.Scope();
        var lead = await check.Get<ILeadRepository>().GetByIdAsync(new LeadId(5121931), Ct);

        Assert.NotNull(lead);
        Assert.Equal(2, lead.Version);
        Assert.Equal(LeadStatus.Accepted, lead.Status);
        Assert.Equal(450.01m, lead.AcceptedPrice!.Amount);
        Assert.Equal("Chris Sanderson", lead.Contact.FullName);
        Assert.Equal("Quinns Rocks 6030", lead.Suburb.ToString());
        Assert.Empty(lead.DomainEvents);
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
        Assert.Equal(2, await check.Db.Events.CountAsync(Ct));
        Assert.Equal("Accepted", (await check.Db.LeadViews.SingleAsync(Ct)).Status);
    }

    [Theory]
    [InlineData("DELETE FROM EventStream")]
    [InlineData("UPDATE EventStream SET Payload = N'tampered'")]
    public async Task The_database_refuses_to_change_stored_events(string statement)
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5577421, 62m);

        await using var scope = app.Scope();
        var error = await Assert.ThrowsAsync<SqlException>(() => scope.Db.Database.ExecuteSqlRawAsync(statement, Ct));

        Assert.Contains("append-only", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, await scope.Db.Events.CountAsync(Ct));
    }

    [Fact]
    public async Task The_restricted_user_runs_the_whole_flow_but_cannot_tamper_with_events()
    {
        await using var admin = await sql.CreateAppAsync(seed: true);
        await using var app = await sql.ConnectAsAppUserAsync(admin);

        await using (var scope = app.Scope())
        {
            Assert.True((await scope.Mediator.Send(new AcceptLeadCommand(5600123), Ct)).IsSuccess);
        }

        await using (var scope = app.Scope())
        {
            Assert.Equal(8, await scope.Get<ProjectionRebuilder>().RebuildAsync(Ct)); // 7 seeded + 1 accepted
        }

        Assert.Equal(1, await app.RunNotificationsAsync());
        Assert.Single(app.Emails());

        await using var check = app.Scope();
        foreach (var statement in (string[])
            [
                "TRUNCATE TABLE EventStream",
                "DELETE FROM EventStream",
                "UPDATE EventStream SET Type = N'x'",
                "DISABLE TRIGGER TR_EventStream_AppendOnly ON EventStream",
                "CREATE TABLE Extra (Id int)",
            ])
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => check.Db.Database.ExecuteSqlRawAsync(statement, Ct));
            Assert.DoesNotContain("append-only", error.Message, StringComparison.Ordinal); // refused before the trigger
        }

        Assert.Equal(8, await check.Db.Events.CountAsync(Ct));
    }

    [Fact]
    public async Task Stored_payloads_round_trip_with_their_value_objects()
    {
        await using var app = await sql.CreateAppAsync();
        await app.AddLeadAsync(5577421, 62m);

        await using var scope = app.Scope();
        var stored = await scope.Db.Events.SingleAsync(Ct);
        var created = Assert.IsType<LeadCreated>(EventSerializer.Deserialize(stored));

        Assert.Equal(new LeadId(5577421), created.LeadId);
        Assert.Equal(Contact.Create("Chris", "Sanderson", "04987654321", "another.fake@hipmail.com").Value, created.Contact);
        Assert.Equal(Suburb.Create("Quinns Rocks", "6030").Value, created.Suburb);
        Assert.Equal(Money.Create(62m).Value, created.Price);
        Assert.Contains("\"contact\":{\"firstName\":\"Chris\"", stored.Payload, StringComparison.Ordinal);
    }
}
