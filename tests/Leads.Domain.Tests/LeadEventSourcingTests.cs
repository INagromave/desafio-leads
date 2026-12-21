using Leads.Domain.Abstractions;
using Leads.Domain.Leads;

namespace Leads.Domain.Tests;

/// <summary>Given past events, when a command runs, then these new events (or this error).</summary>
public sealed class LeadEventSourcingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_raises_LeadCreated_with_the_validated_data_and_starts_New()
    {
        var created = LeadBuilder.Created();

        var lead = Lead.Create(
            created.LeadId, created.Contact, created.Suburb, " Painters ", created.Description, created.Price, created.OccurredAt).Value;

        Assert.Equal(created, Assert.Single(lead.DomainEvents));
        Assert.Equal(LeadStatus.New, lead.Status);
        Assert.Equal(0, lead.Version);
        Assert.Null(lead.DecidedAt);
    }

    [Fact]
    public void Replaying_the_history_restores_the_state_and_the_version()
    {
        var accepted = new LeadAccepted(new LeadId(5577421), Money.Create(600m).Value, Money.Create(540m).Value, Now);

        var lead = Lead.FromHistory([LeadBuilder.Created(600m), accepted]);

        Assert.Equal(new LeadId(5577421), lead.Id);
        Assert.Equal("Bill Smith", lead.Contact.FullName);
        Assert.Equal(LeadStatus.Accepted, lead.Status);
        Assert.Equal(540m, lead.AcceptedPrice!.Amount);
        Assert.Equal(Now, lead.DecidedAt);
        Assert.Equal(2, lead.Version);
        Assert.Empty(lead.DomainEvents);
    }

    [Fact]
    public void Replaying_does_not_re_run_business_rules()
    {
        // Events are facts: an acceptance stored under an older pricing rule must replay as stored.
        var acceptedWithoutDiscount = new LeadAccepted(new LeadId(5577421), Money.Create(600m).Value, Money.Create(600m).Value, Now);

        var lead = Lead.FromHistory([LeadBuilder.Created(600m), acceptedWithoutDiscount]);

        Assert.Equal(600m, lead.AcceptedPrice!.Amount);
    }

    [Fact]
    public void Committing_moves_new_events_into_the_version()
    {
        var lead = LeadBuilder.NewLead(600m);
        lead.Accept(Now);
        Assert.Equal(1, lead.Version);

        lead.MarkEventsAsCommitted();

        Assert.Equal(2, lead.Version);
        Assert.Empty(lead.DomainEvents);
    }

    [Fact]
    public void Given_a_declined_lead_when_accepted_then_conflict_and_no_new_event()
    {
        var lead = Lead.FromHistory([LeadBuilder.Created(), new LeadDeclined(new LeadId(5577421), Now)]);

        var result = lead.Accept(Now.AddMinutes(1));

        Assert.Equal(ErrorType.Conflict, result.Error?.Type);
        Assert.Empty(lead.DomainEvents);
    }

    [Fact]
    public void A_history_without_LeadCreated_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => Lead.FromHistory([]));
        Assert.Throws<ArgumentException>(() => Lead.FromHistory([new UnknownEvent(Now)]));
    }

    private sealed record UnknownEvent(DateTimeOffset OccurredAt) : IDomainEvent;
}
