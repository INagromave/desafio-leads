using System.Globalization;

namespace Leads.Domain.Leads;

/// <summary>The lead's job number, as shown on the card ("Job ID: 5577421").</summary>
public readonly record struct LeadId(int Value)
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
