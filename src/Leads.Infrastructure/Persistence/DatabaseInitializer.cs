using Leads.Domain.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Leads.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>Applies pending migrations and, on an empty database, inserts the sample leads.</summary>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LeadsDbContext>();

        await db.Database.MigrateAsync(cancellationToken);

        if (await db.Leads.AnyAsync(cancellationToken))
        {
            return;
        }

        db.Leads.AddRange(SampleLeads.Create());
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>The leads from the challenge screenshots, plus one above US$ 500 to show the discount.</summary>
internal static class SampleLeads
{
    private static readonly TimeSpan Sydney = TimeSpan.FromHours(11);
    private static readonly TimeSpan Perth = TimeSpan.FromHours(8);

    public static IEnumerable<Lead> Create()
    {
        yield return Lead(5577421, "Bill", "Turner", "0400111222", "bill.turner@mailinator.com",
            "Yanderra", "2574", "Painters",
            "Need to paint 2 aluminum windows and a sliding glass door",
            62.00m, new DateTimeOffset(2026, 1, 4, 14, 37, 0, Sydney));

        yield return Lead(5588872, "Craig", "Wilson", "0400333444", "craig.wilson@mailinator.com",
            "Woolooware", "2230", "Interior Painters",
            "internal walls 3 colours",
            49.00m, new DateTimeOffset(2026, 1, 4, 13, 15, 0, Sydney));

        yield return Lead(5600123, "Daniel", "Harris", "0400555666", "daniel.harris@mailinator.com",
            "Kellyville", "2155", "Kitchen Renovations",
            "Full kitchen renovation: remove existing cabinets, install new benchtops and splashback",
            750.00m, new DateTimeOffset(2026, 1, 3, 9, 20, 0, Sydney));

        yield return Accepted(Lead(5141895, "Pete", null, "0412345678", "fake@mailinator.com",
            "Carramar", "6031", "General Building Work",
            "Plaster exposed brick walls (see photos), square off 2 archways (see photos), and expand pantry (see photos).",
            26.00m, new DateTimeOffset(2018, 9, 5, 10, 36, 0, Perth)));

        yield return Accepted(Lead(5121931, "Chris", "Sanderson", "04987654321", "another.fake@hipmail.com",
            "Quinns Rocks", "6030", "Home Renovations",
            "There is a two story building at the front of the main house that's about 10x5 that would like to convert into self contained living area.",
            32.00m, new DateTimeOffset(2018, 8, 30, 11, 14, 0, Perth)));
    }

    private static Lead Lead(
        int id, string firstName, string? lastName, string phone, string email,
        string suburb, string postcode, string category, string description,
        decimal price, DateTimeOffset createdAt) =>
        Domain.Leads.Lead.Create(
            new LeadId(id),
            Contact.Create(firstName, lastName, phone, email).Value,
            Suburb.Create(suburb, postcode).Value,
            category,
            description,
            Money.Create(price).Value,
            createdAt).Value;

    // Historical acceptance: sales already knew about it, so its event is not sent again.
    private static Lead Accepted(Lead lead)
    {
        lead.Accept(lead.CreatedAt.AddHours(2));
        lead.ClearDomainEvents();
        return lead;
    }
}
