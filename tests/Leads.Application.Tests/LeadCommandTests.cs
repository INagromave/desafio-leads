using Leads.Application.Features.Leads;
using Leads.Domain.Abstractions;
using Leads.Domain.Leads;

namespace Leads.Application.Tests;

public sealed class LeadCommandTests : IDisposable
{
    private readonly TestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Accept_applies_the_rule_stamps_the_clock_and_saves_once()
    {
        var lead = _host.Leads.Add(TestHost.NewLead(price: 600m));

        var result = await _host.Mediator.Send(new AcceptLeadCommand(lead.Id.Value), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(LeadStatus.Accepted, lead.Status);
        Assert.Equal(540m, lead.AcceptedPrice!.Amount);
        Assert.Equal(TestHost.Now, lead.DecidedAt);
        Assert.Equal(1, _host.Leads.Saves);
    }

    [Fact]
    public async Task Decline_declines_and_saves_once()
    {
        var lead = _host.Leads.Add(TestHost.NewLead());

        var result = await _host.Mediator.Send(new DeclineLeadCommand(lead.Id.Value), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(LeadStatus.Declined, lead.Status);
        Assert.Equal(1, _host.Leads.Saves);
    }

    [Fact]
    public async Task Unknown_lead_is_not_found_and_nothing_is_saved()
    {
        var accept = await _host.Mediator.Send(new AcceptLeadCommand(999), TestContext.Current.CancellationToken);
        var decline = await _host.Mediator.Send(new DeclineLeadCommand(999), TestContext.Current.CancellationToken);

        Assert.Equal(ErrorType.NotFound, accept.Error?.Type);
        Assert.Equal(ErrorType.NotFound, decline.Error?.Type);
        Assert.Equal(0, _host.Leads.Saves);
    }

    [Fact]
    public async Task Deciding_an_already_decided_lead_is_a_conflict_and_nothing_is_saved()
    {
        var lead = _host.Leads.Add(TestHost.NewLead());
        lead.Accept(TestHost.Now);

        var accept = await _host.Mediator.Send(new AcceptLeadCommand(lead.Id.Value), TestContext.Current.CancellationToken);
        var decline = await _host.Mediator.Send(new DeclineLeadCommand(lead.Id.Value), TestContext.Current.CancellationToken);

        Assert.Equal(ErrorType.Conflict, accept.Error?.Type);
        Assert.Equal(ErrorType.Conflict, decline.Error?.Type);
        Assert.Equal(0, _host.Leads.Saves);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Invalid_id_is_rejected_by_the_pipeline_before_the_handler_runs(int leadId)
    {
        var accept = await _host.Mediator.Send(new AcceptLeadCommand(leadId), TestContext.Current.CancellationToken);
        var decline = await _host.Mediator.Send(new DeclineLeadCommand(leadId), TestContext.Current.CancellationToken);

        Assert.Equal(ErrorType.Validation, accept.Error?.Type);
        Assert.Equal(ErrorType.Validation, decline.Error?.Type);
        Assert.Equal(0, _host.Leads.Lookups);
    }
}
