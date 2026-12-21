using FluentValidation;
using Leads.Application.Abstractions;
using Leads.Domain.Abstractions;
using Leads.Domain.Leads;

namespace Leads.Application.Features.Leads;

public sealed record DeclineLeadCommand(int LeadId) : ICommand;

internal sealed class DeclineLeadCommandValidator : AbstractValidator<DeclineLeadCommand>
{
    public DeclineLeadCommandValidator() =>
        RuleFor(command => command.LeadId).GreaterThan(0);
}

internal sealed class DeclineLeadCommandHandler(
    ILeadRepository leads,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<DeclineLeadCommand>
{
    public async Task<Result> Handle(DeclineLeadCommand command, CancellationToken cancellationToken)
    {
        var id = new LeadId(command.LeadId);
        var lead = await leads.GetByIdAsync(id, cancellationToken);
        if (lead is null)
        {
            return LeadErrors.NotFound(id);
        }

        var result = lead.Decline(clock.GetUtcNow());
        if (result.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return result;
    }
}
