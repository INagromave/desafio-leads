using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Leads.Infrastructure.Persistence;

/// <summary>Lets `dotnet ef` build the model without starting the API. Adding a migration does not connect.</summary>
internal sealed class LeadsDbContextFactory : IDesignTimeDbContextFactory<LeadsDbContext>
{
    public LeadsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<LeadsDbContext>()
            .UseSqlServer("Server=localhost;Database=Leads;TrustServerCertificate=True")
            .Options);
}
