using Leads.Application.Abstractions;
using Leads.Application.Features.Leads;
using Leads.Domain.Leads;

namespace Leads.Application.Tests;

public sealed class LeadQueryAndNotificationTests : IDisposable
{
    private readonly TestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Queries_return_what_the_read_side_projects()
    {
        var invited = new InvitedLeadResponse(1, "Bill", TestHost.Now, "Yanderra", "2574", "Painters", "d", 62m, "USD");
        var accepted = new AcceptedLeadResponse(
            2, "Chris Sanderson", "04987654321", "c@x.com", TestHost.Now, "Quinns Rocks", "6030", "Home Renovations", "d", 32m, "USD");
        _host.Queries.Invited.Add(invited);
        _host.Queries.Accepted.Add(accepted);

        var invitedResult = await _host.Mediator.Send(new GetInvitedLeadsQuery(), TestContext.Current.CancellationToken);
        var acceptedResult = await _host.Mediator.Send(new GetAcceptedLeadsQuery(), TestContext.Current.CancellationToken);

        Assert.Equal([invited], invitedResult.Value);
        Assert.Equal([accepted], acceptedResult.Value);
    }

    [Fact]
    public async Task LeadAccepted_sends_one_email_to_sales_with_the_charged_price()
    {
        var lead = _host.Leads.Add(TestHost.NewLead(price: 600m));
        lead.Accept(TestHost.Now);
        var accepted = Assert.IsType<LeadAccepted>(Assert.Single(lead.DomainEvents));

        await _host.Mediator.Publish(new DomainEventNotification<LeadAccepted>(accepted), TestContext.Current.CancellationToken);

        var email = Assert.Single(_host.Email.Sent);
        Assert.Equal("vendas@test.com", email.To);
        Assert.Equal("lead-5577421-accepted", email.MessageId);
        Assert.Equal("Lead 5577421 accepted", email.Subject);
        Assert.Contains("USD 540.00 (offered at USD 600.00, 10% discount applied)", email.Body, StringComparison.Ordinal);
        Assert.Contains("Bill Smith, 0412345678, bill@mailinator.com", email.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LeadAccepted_without_discount_does_not_mention_one()
    {
        var lead = _host.Leads.Add(TestHost.NewLead(price: 62m));
        lead.Accept(TestHost.Now);
        var accepted = Assert.IsType<LeadAccepted>(Assert.Single(lead.DomainEvents));

        await _host.Mediator.Publish(new DomainEventNotification<LeadAccepted>(accepted), TestContext.Current.CancellationToken);

        var email = Assert.Single(_host.Email.Sent);
        Assert.Contains("Price:       USD 62.00", email.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("discount", email.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LeadAccepted_for_a_missing_lead_throws_so_the_subscription_retries()
    {
        var accepted = new LeadAccepted(new LeadId(42), Money.Create(10m).Value, Money.Create(10m).Value, TestHost.Now);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _host.Mediator.Publish(new DomainEventNotification<LeadAccepted>(accepted), TestContext.Current.CancellationToken));

        Assert.Empty(_host.Email.Sent);
    }
}
