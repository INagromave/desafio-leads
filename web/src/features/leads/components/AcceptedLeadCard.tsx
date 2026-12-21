import { formatPrice } from '../../../shared/lib/format'
import { MailIcon, PhoneIcon } from '../../../shared/ui/icons'
import type { AcceptedLead } from '../api'
import { LeadCard } from './LeadCard'

export function AcceptedLeadCard({ lead }: { lead: AcceptedLead }) {
  return (
    <LeadCard
      id={lead.id}
      name={lead.contactFullName}
      createdAt={lead.createdAt}
      suburb={lead.suburb}
      postcode={lead.postcode}
      category={lead.category}
      extraDetail={
        <span className="lead-card__detail">{formatPrice(lead.price, lead.currency)} Lead Invitation</span>
      }
    >
      <div className="lead-card__section lead-card__body">
        <div className="lead-card__contact">
          <a className="contact-link" href={`tel:${lead.contactPhoneNumber}`}>
            <PhoneIcon />
            {lead.contactPhoneNumber}
          </a>
          <a className="contact-link" href={`mailto:${lead.contactEmail}`}>
            <MailIcon />
            {lead.contactEmail}
          </a>
        </div>
        <p className="lead-card__description">{lead.description}</p>
      </div>
    </LeadCard>
  )
}
