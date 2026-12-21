namespace Leads.Domain.Leads;

public enum LeadStatus
{
    /// <summary>Waiting for a decision; shown in the Invited tab.</summary>
    New = 0,
    Accepted = 1,
    Declined = 2,
}
