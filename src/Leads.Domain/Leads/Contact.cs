using System.Net.Mail;
using Leads.Domain.Abstractions;

namespace Leads.Domain.Leads;

public sealed record Contact
{
    private Contact(string firstName, string? lastName, string phoneNumber, string email)
    {
        FirstName = firstName;
        LastName = lastName;
        PhoneNumber = phoneNumber;
        Email = email;
    }

    public string FirstName { get; }

    /// <summary>Optional: some contacts only give a first name.</summary>
    public string? LastName { get; }

    public string PhoneNumber { get; }

    public string Email { get; }

    public string FullName => LastName is null ? FirstName : $"{FirstName} {LastName}";

    public static Result<Contact> Create(string firstName, string? lastName, string phoneNumber, string email)
    {
        if (string.IsNullOrWhiteSpace(firstName))
        {
            return LeadErrors.ContactFirstNameRequired;
        }

        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            return LeadErrors.ContactPhoneRequired;
        }

        var trimmedEmail = email?.Trim();
        if (!IsPlainAddress(trimmedEmail))
        {
            return LeadErrors.ContactEmailInvalid;
        }

        return new Contact(
            firstName.Trim(),
            string.IsNullOrWhiteSpace(lastName) ? null : lastName.Trim(),
            phoneNumber.Trim(),
            trimmedEmail!);
    }

    // Accepts "user@host" only: no display name ("Bill <bill@x.com>").
    private static bool IsPlainAddress(string? email) =>
        !string.IsNullOrEmpty(email)
        && MailAddress.TryCreate(email, out var address)
        && address.Address == email;
}
