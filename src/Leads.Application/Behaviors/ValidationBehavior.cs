using FluentValidation;
using Leads.Domain.Abstractions;
using MediatR;

namespace Leads.Application.Behaviors;

/// <summary>Runs the request's validators and turns their failures into a Validation result.</summary>
internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : IFailureFactory<TResponse>
{
    public const string ErrorCode = "Request.Invalid";

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var failures = new List<string>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(request, cancellationToken);
            failures.AddRange(result.Errors.Select(error => error.ErrorMessage));
        }

        return failures.Count == 0
            ? await next(cancellationToken)
            : TResponse.FromError(DomainError.Validation(ErrorCode, string.Join(" ", failures)));
    }
}
