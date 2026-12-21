using Leads.Application.Features.Leads;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Leads.Api.Endpoints;

internal static class LeadEndpoints
{
    public static IEndpointRouteBuilder MapLeadEndpoints(this IEndpointRouteBuilder app)
    {
        var leads = app.MapGroup("/api/leads").WithTags("Leads");

        leads.MapGet("/invited", GetInvitedAsync)
            .WithName("GetInvitedLeads")
            .WithSummary("Leads waiting for a decision (Invited tab). Contact details are hidden.");

        leads.MapGet("/accepted", GetAcceptedAsync)
            .WithName("GetAcceptedLeads")
            .WithSummary("Accepted leads with full contact details and the price charged (Accepted tab).");

        leads.MapPost("/{id:int}/accept", AcceptAsync)
            .WithName("AcceptLead")
            .WithSummary("Accepts a new lead; above US$ 500 it is charged with a 10% discount and sales is notified.");

        leads.MapPost("/{id:int}/decline", DeclineAsync)
            .WithName("DeclineLead")
            .WithSummary("Declines a new lead.");

        return app;
    }

    private static async Task<Results<Ok<IReadOnlyList<InvitedLeadResponse>>, ProblemHttpResult>> GetInvitedAsync(
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetInvitedLeadsQuery(), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<Results<Ok<IReadOnlyList<AcceptedLeadResponse>>, ProblemHttpResult>> GetAcceptedAsync(
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAcceptedLeadsQuery(), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AcceptAsync(
        int id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcceptLeadCommand(id), cancellationToken);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error!.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeclineAsync(
        int id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeclineLeadCommand(id), cancellationToken);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error!.ToProblem();
    }
}
