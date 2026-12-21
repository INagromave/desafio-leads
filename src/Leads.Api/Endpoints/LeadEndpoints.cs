using Leads.Application.Features.Leads;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Leads.Api.Endpoints;

internal static class LeadEndpoints
{
    public static IEndpointRouteBuilder MapLeadEndpoints(this IEndpointRouteBuilder app)
    {
        var leads = app.MapGroup("/api/leads")
            .WithTags("Leads")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        leads.MapGet("/invited", GetInvitedAsync)
            .WithName("GetInvitedLeads")
            .WithSummary("A page of leads waiting for a decision (Invited tab). Contact details are hidden.");

        leads.MapGet("/accepted", GetAcceptedAsync)
            .WithName("GetAcceptedLeads")
            .WithSummary("A page of accepted leads with full contact details and the price charged (Accepted tab).");

        leads.MapPost("/{id:int}/accept", AcceptAsync)
            .WithName("AcceptLead")
            .WithSummary("Accepts a new lead; above US$ 500 it is charged with a 10% discount and sales is notified.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        leads.MapPost("/{id:int}/decline", DeclineAsync)
            .WithName("DeclineLead")
            .WithSummary("Declines a new lead.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<Results<Ok<Page<InvitedLeadResponse>>, ProblemHttpResult>> GetInvitedAsync(
        ISender sender,
        CancellationToken cancellationToken,
        string? cursor = null,
        int limit = IPagedQuery.DefaultLimit)
    {
        var result = await sender.Send(new GetInvitedLeadsQuery(cursor, limit), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<Results<Ok<Page<AcceptedLeadResponse>>, ProblemHttpResult>> GetAcceptedAsync(
        ISender sender,
        CancellationToken cancellationToken,
        string? cursor = null,
        int limit = IPagedQuery.DefaultLimit)
    {
        var result = await sender.Send(new GetAcceptedLeadsQuery(cursor, limit), cancellationToken);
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
