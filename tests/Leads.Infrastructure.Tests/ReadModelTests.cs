using Leads.Application.Features.Leads;
using Leads.Infrastructure.Persistence;
using Leads.Infrastructure.ReadModel;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Tests;

public sealed class ReadModelTests(SqlServerFixture sql)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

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

        var (invited, accepted) = await ListBothTabsAsync(app);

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

    [Fact]
    public async Task Pages_neither_skip_nor_repeat_leads_even_when_one_leaves_the_list_in_between()
    {
        await using var app = await sql.CreateAppAsync();
        var sameInstant = app.Clock.GetUtcNow().AddDays(-1);
        for (var id = 1; id <= 5; id++)
        {
            await app.AddLeadAsync(id, 62m, sameInstant); // ties: only the Id orders them
        }

        await using var scope = app.Scope();
        var first = (await scope.Mediator.Send(new GetInvitedLeadsQuery(Limit: 2), Ct)).Value;
        Assert.Equal([5, 4], first.Items.Select(lead => lead.Id));

        await scope.Mediator.Send(new DeclineLeadCommand(5), Ct); // an offset would now skip lead 3

        var second = (await scope.Mediator.Send(new GetInvitedLeadsQuery(first.NextCursor, 2), Ct)).Value;
        Assert.Equal([3, 2], second.Items.Select(lead => lead.Id));

        var last = (await scope.Mediator.Send(new GetInvitedLeadsQuery(second.NextCursor, 2), Ct)).Value;
        Assert.Equal([1], last.Items.Select(lead => lead.Id));
        Assert.Null(last.NextCursor);
    }

    [Fact]
    public async Task The_read_model_can_be_deleted_and_rebuilt_from_the_events_alone()
    {
        await using var app = await sql.CreateAppAsync(seed: true);
        await using (var scope = app.Scope())
        {
            await scope.Mediator.Send(new AcceptLeadCommand(5600123), Ct);
            await scope.Mediator.Send(new DeclineLeadCommand(5588872), Ct);
        }

        var before = await ListBothTabsAsync(app);

        await using (var scope = app.Scope())
        {
            await scope.Db.LeadViews.ExecuteDeleteAsync(Ct);
        }

        var wiped = await ListBothTabsAsync(app);
        Assert.Empty(wiped.Invited);
        Assert.Empty(wiped.Accepted);

        await using (var scope = app.Scope())
        {
            Assert.Equal(9, await scope.Get<ProjectionRebuilder>().RebuildAsync(Ct)); // 5 created + 2 seeded accepts + 2
        }

        var after = await ListBothTabsAsync(app);
        Assert.Equal(before.Invited, after.Invited);
        Assert.Equal(before.Accepted, after.Accepted);
    }

    [Fact]
    public async Task Initializer_stores_the_samples_as_events_once_and_does_not_email_history()
    {
        await using var app = await sql.CreateAppAsync(seed: true);

        await using (var scope = app.Scope())
        {
            await DatabaseInitializer.InitializeAsync(scope.Get<IServiceProvider>(), Ct);
            Assert.Equal(7, await scope.Db.Events.CountAsync(Ct));
        }

        var (invited, accepted) = await ListBothTabsAsync(app);
        Assert.Equal([5577421, 5588872, 5600123], invited.Select(lead => lead.Id));
        Assert.Equal([5141895, 5121931], accepted.Select(lead => lead.Id));
        Assert.Equal("Pete", accepted[0].ContactFullName);

        Assert.Equal(0, await app.RunNotificationsAsync());
        Assert.Empty(app.Emails());
    }

    private static async Task<(IReadOnlyList<InvitedLeadResponse> Invited, IReadOnlyList<AcceptedLeadResponse> Accepted)> ListBothTabsAsync(TestApp app)
    {
        await using var scope = app.Scope();
        return (
            (await scope.Mediator.Send(new GetInvitedLeadsQuery(), Ct)).Value.Items,
            (await scope.Mediator.Send(new GetAcceptedLeadsQuery(), Ct)).Value.Items);
    }
}
