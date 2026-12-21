using Leads.Domain.Leads;

namespace Leads.Domain.Tests;

internal static class LeadBuilder
{
    public static readonly DateTimeOffset CreatedAt = new(2026, 1, 4, 14, 37, 0, TimeSpan.Zero);

    public static LeadCreated Created(decimal price = 62m) =>
        new(
            new LeadId(5577421),
            Contact.Create("Bill", "Smith", "0412345678", "bill@mailinator.com").Value,
            Suburb.Create("Yanderra", "2574").Value,
            "Painters",
            "Need to paint 2 aluminum windows and a sliding glass door",
            Money.Create(price).Value,
            CreatedAt);

    /// <summary>A lead already stored: its LeadCreated is history, not a pending event.</summary>
    public static Lead NewLead(decimal price = 62m) => Lead.FromHistory([Created(price)]);
}
