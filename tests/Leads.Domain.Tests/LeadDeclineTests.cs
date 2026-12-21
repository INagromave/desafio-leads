using Leads.Domain.Abstractions;
using Leads.Domain.Leads;

namespace Leads.Domain.Tests;

public sealed class LeadDeclineTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Decline_moves_the_lead_to_declined_without_pricing_it()
    {
        var lead = LeadBuilder.NewLead(600m);

        var result = lead.Decline(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(LeadStatus.Declined, lead.Status);
        Assert.Equal(Now, lead.DecidedAt);
        Assert.Null(lead.AcceptedPrice);
        var declined = Assert.IsType<LeadDeclined>(Assert.Single(lead.DomainEvents));
        Assert.Equal(lead.Id, declined.LeadId);
    }

    [Fact]
    public void Declining_an_accepted_lead_is_a_conflict()
    {
        var lead = LeadBuilder.NewLead();
        lead.Accept(Now);

        var result = lead.Decline(Now);

        Assert.Equal(ErrorType.Conflict, result.Error?.Type);
        Assert.Equal(LeadStatus.Accepted, lead.Status);
        Assert.Single(lead.DomainEvents);
    }
}
