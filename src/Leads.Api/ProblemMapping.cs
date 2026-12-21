using Leads.Application.Abstractions;
using Leads.Domain.Abstractions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Leads.Api;

internal static class ProblemMapping
{
    /// <summary>Same extension key on every problem, so the SPA can branch on a stable code.</summary>
    public const string CodeExtension = "code";

    public static ProblemHttpResult ToProblem(this DomainError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return TypedResults.Problem(
            detail: error.Description,
            statusCode: StatusCodeFor(error.Type),
            extensions: new Dictionary<string, object?> { [CodeExtension] = error.Code });
    }

    private static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unmapped error type."),
    };
}

/// <summary>Lost optimistic-concurrency race: same answer as a business conflict.</summary>
internal sealed class ConcurrencyConflictExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public const string Code = "Lead.ConcurrentChange";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not ConcurrencyConflictException conflict)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = StatusCodes.Status409Conflict,
                Detail = conflict.Message,
                Extensions = { [ProblemMapping.CodeExtension] = Code },
            },
        });
    }
}
