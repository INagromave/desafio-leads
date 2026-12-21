using FluentValidation;
using Leads.Application.Abstractions;
using Leads.Domain.Abstractions;
using Leads.Domain.Leads;

namespace Leads.Application.Features.Leads;

public sealed record AcceptLeadCommand(int LeadId) : ICommand;

internal sealed class AcceptLeadCommandValidator : AbstractValidator<AcceptLeadCommand>
{
    public AcceptLeadCommandValidator() =>
        RuleFor(command => command.LeadId).GreaterThan(0);
}

internal sealed class AcceptLeadCommandHandler(
    ILeadRepository leads,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<AcceptLeadCommand>
{
    public async Task<Result> Handle(AcceptLeadCommand command, CancellationToken cancellationToken)
    {
        var id = new LeadId(command.LeadId);
        var lead = await leads.GetByIdAsync(id, cancellationToken);
        if (lead is null)
        {
            return LeadErrors.NotFound(id);
        }

        var result = lead.Accept(clock.GetUtcNow());
        if (result.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return result;
    }
}
