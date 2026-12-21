using Leads.Application.Abstractions;
using Leads.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace Leads.Infrastructure.Persistence;

internal sealed class LeadRepository(LeadsDbContext db) : ILeadRepository
{
    public Task<Lead?> GetByIdAsync(LeadId id, CancellationToken cancellationToken) =>
        db.Leads.FirstOrDefaultAsync(lead => lead.Id == id, cancellationToken);
}
