using Leads.Domain.Abstractions;

namespace Leads.Domain.Leads;

public static class LeadErrors
{
    public static readonly DomainError PriceMustBePositive =
        DomainError.Validation("Lead.Price.NotPositive", "The lead price must be greater than zero.");

    public static readonly DomainError PriceWithMoreThanTwoDecimals =
        DomainError.Validation("Lead.Price.Precision", "The lead price cannot have more than two decimal places.");

    public static readonly DomainError InvalidCurrency =
        DomainError.Validation("Lead.Price.Currency", "The currency must be a three-letter ISO 4217 code.");

    public static readonly DomainError ContactFirstNameRequired =
        DomainError.Validation("Lead.Contact.FirstName", "The contact first name is required.");

    public static readonly DomainError ContactPhoneRequired =
        DomainError.Validation("Lead.Contact.Phone", "The contact phone number is required.");

    public static readonly DomainError ContactEmailInvalid =
        DomainError.Validation("Lead.Contact.Email", "The contact email is not a valid address.");

    public static readonly DomainError SuburbNameRequired =
        DomainError.Validation("Lead.Suburb.Name", "The suburb name is required.");

    public static readonly DomainError SuburbPostcodeRequired =
        DomainError.Validation("Lead.Suburb.Postcode", "The suburb postcode is required.");

    public static readonly DomainError CategoryRequired =
        DomainError.Validation("Lead.Category", "The lead category is required.");

    public static readonly DomainError DescriptionRequired =
        DomainError.Validation("Lead.Description", "The lead description is required.");

    public static DomainError NotFound(LeadId id) =>
        DomainError.NotFound("Lead.NotFound", $"Lead {id} was not found.");

    public static DomainError NotPending(LeadId id, LeadStatus status) =>
        DomainError.Conflict("Lead.NotPending", $"Lead {id} is already {status.ToString().ToLowerInvariant()}.");
}
