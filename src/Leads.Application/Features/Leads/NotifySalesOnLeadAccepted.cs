using System.Globalization;
using Leads.Application.Abstractions;
using Leads.Domain.Leads;
using MediatR;
using Microsoft.Extensions.Options;

namespace Leads.Application.Features.Leads;

public sealed class SalesNotificationOptions
{
    public const string SectionName = "SalesNotification";

    public string Recipient { get; set; } = "vendas@test.com";
}

/// <summary>Tells the sales team about an accepted lead. Runs after the acceptance was committed.</summary>
internal sealed class NotifySalesOnLeadAccepted(
    ILeadRepository leads,
    IEmailSender emailSender,
    IOptions<SalesNotificationOptions> options) : INotificationHandler<DomainEventNotification<LeadAccepted>>
{
    public async Task Handle(DomainEventNotification<LeadAccepted> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        var accepted = notification.DomainEvent;

        // The event was stored in the lead's own stream, so a missing lead is a bug, not a business
        // case: throwing keeps the subscription's checkpoint here, to be retried and investigated.
        var lead = await leads.GetByIdAsync(accepted.LeadId, cancellationToken)
            ?? throw new InvalidOperationException($"Lead {accepted.LeadId} from a LeadAccepted event does not exist.");

        var message = new EmailMessage(
            MessageId: $"lead-{accepted.LeadId}-accepted",
            To: options.Value.Recipient,
            Subject: $"Lead {accepted.LeadId} accepted",
            Body: BuildBody(lead, accepted));

        await emailSender.SendAsync(message, cancellationToken);
    }

    private static string BuildBody(Lead lead, LeadAccepted accepted)
    {
        var discount = accepted.DiscountApplied
            ? $" (offered at {accepted.OriginalPrice}, {LeadPricing.DiscountPercentage.ToString(CultureInfo.InvariantCulture)}% discount applied)"
            : string.Empty;

        return string.Join(
            Environment.NewLine,
            $"Lead {accepted.LeadId} was accepted at {accepted.OccurredAt.ToString("u", CultureInfo.InvariantCulture)}.",
            string.Empty,
            $"Contact:     {lead.Contact.FullName}, {lead.Contact.PhoneNumber}, {lead.Contact.Email}",
            $"Suburb:      {lead.Suburb}",
            $"Category:    {lead.Category}",
            $"Description: {lead.Description}",
            $"Price:       {accepted.AcceptedPrice}{discount}");
    }
}
