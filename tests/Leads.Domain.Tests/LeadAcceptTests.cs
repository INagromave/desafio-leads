using Leads.Domain.Abstractions;
using Leads.Domain.Leads;

namespace Leads.Domain.Tests;

public sealed class LeadAcceptTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(62.00, 62.00)]
    [InlineData(500.00, 500.00)] // the threshold itself is not "above 500"
    [InlineData(500.01, 450.01)] // 450.009 rounds to 450.01
    [InlineData(600.00, 540.00)]
    [InlineData(1234.55, 1111.10)] // 1111.095 rounds half away from zero
    public void Accept_discounts_only_above_500_and_keeps_the_offered_price(decimal price, decimal expected)
    {
        var lead = LeadBuilder.NewLead(price);

        var result = lead.Accept(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, lead.AcceptedPrice!.Amount);
        Assert.Equal(price, lead.Price.Amount);
    }

    [Fact]
    public void Accept_moves_the_lead_to_accepted_and_records_when()
    {
        var lead = LeadBuilder.NewLead();

        lead.Accept(Now);

        Assert.Equal(LeadStatus.Accepted, lead.Status);
        Assert.Equal(Now, lead.DecidedAt);
    }

    [Fact]
    public void Accept_raises_LeadAccepted_with_both_prices()
    {
        var lead = LeadBuilder.NewLead(600m);

        lead.Accept(Now);

        var accepted = Assert.IsType<LeadAccepted>(Assert.Single(lead.DomainEvents));
        Assert.Equal(lead.Id, accepted.LeadId);
        Assert.Equal(600m, accepted.OriginalPrice.Amount);
        Assert.Equal(540m, accepted.AcceptedPrice.Amount);
        Assert.True(accepted.DiscountApplied);
        Assert.Equal(Now, accepted.OccurredAt);
    }

    [Fact]
    public void Accept_without_discount_reports_no_discount_applied()
    {
        var lead = LeadBuilder.NewLead(62m);

        lead.Accept(Now);

        var accepted = Assert.IsType<LeadAccepted>(Assert.Single(lead.DomainEvents));
        Assert.False(accepted.DiscountApplied);
    }

    [Fact]
    public void Accepting_twice_is_a_conflict_and_does_not_discount_again()
    {
        var lead = LeadBuilder.NewLead(600m);
        lead.Accept(Now);

        var second = lead.Accept(Now.AddMinutes(1));

        Assert.Equal(ErrorType.Conflict, second.Error?.Type);
        Assert.Equal(540m, lead.AcceptedPrice!.Amount);
        Assert.Equal(Now, lead.DecidedAt);
        Assert.Single(lead.DomainEvents);
    }

    [Fact]
    public void Accepting_a_declined_lead_is_a_conflict()
    {
        var lead = LeadBuilder.NewLead();
        lead.Decline(Now);

        var result = lead.Accept(Now);

        Assert.Equal(ErrorType.Conflict, result.Error?.Type);
        Assert.Equal(LeadStatus.Declined, lead.Status);
        Assert.Null(lead.AcceptedPrice);
    }
}
