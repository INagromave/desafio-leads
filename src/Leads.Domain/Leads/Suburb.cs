using Leads.Domain.Abstractions;

namespace Leads.Domain.Leads;

/// <summary>Where the job is, as shown on the card ("Yanderra 2574").</summary>
public sealed record Suburb
{
    private Suburb(string name, string postcode)
    {
        Name = name;
        Postcode = postcode;
    }

    public string Name { get; }

    public string Postcode { get; }

    public static Result<Suburb> Create(string name, string postcode)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return LeadErrors.SuburbNameRequired;
        }

        if (string.IsNullOrWhiteSpace(postcode))
        {
            return LeadErrors.SuburbPostcodeRequired;
        }

        return new Suburb(name.Trim(), postcode.Trim());
    }

    public override string ToString() => $"{Name} {Postcode}";
}
