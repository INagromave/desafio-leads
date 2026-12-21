import { formatPrice } from '../../../shared/lib/format'
import type { InvitedLead, LeadDecision } from '../api'
import { LeadCard } from './LeadCard'

interface InvitedLeadCardProps {
  lead: InvitedLead
  onDecide: (id: number, decision: LeadDecision) => void
  disabled: boolean
}

export function InvitedLeadCard({ lead, onDecide, disabled }: InvitedLeadCardProps) {
  return (
    <LeadCard
      id={lead.id}
      name={lead.contactFirstName}
      createdAt={lead.createdAt}
      suburb={lead.suburb}
      postcode={lead.postcode}
      category={lead.category}
    >
      <div className="lead-card__section">
        <p className="lead-card__description">{lead.description}</p>
      </div>

      <footer className="lead-card__section lead-card__actions">
        <button
          type="button"
          className="button button--primary"
          disabled={disabled}
          onClick={() => onDecide(lead.id, 'accept')}
        >
          Accept
        </button>
        <button
          type="button"
          className="button button--secondary"
          disabled={disabled}
          onClick={() => onDecide(lead.id, 'decline')}
        >
          Decline
        </button>
        <span className="lead-card__price">
          <strong>{formatPrice(lead.price, lead.currency)}</strong> Lead Invitation
        </span>
      </footer>
    </LeadCard>
  )
}
