import type { LeadDecision } from '../api'
import { useAcceptedLeads, useDecideLead, useInvitedLeads } from '../hooks'
import { AcceptedLeadCard } from './AcceptedLeadCard'
import { InvitedLeadCard } from './InvitedLeadCard'
import { LeadList } from './LeadList'

export function InvitedPanel() {
  const leads = useInvitedLeads()
  const decide = useDecideLead()

  const onDecide = (id: number, decision: LeadDecision) => decide.mutate({ id, decision })

  return (
    <>
      {decide.error && (
        <div className="banner banner--error" role="alert">
          <span>{decide.error.message}</span>
          <button type="button" className="banner__close" onClick={() => decide.reset()} aria-label="Dismiss">
            ×
          </button>
        </div>
      )}
      <LeadList
        query={leads}
        empty="No new leads right now."
        render={(lead) => (
          <InvitedLeadCard key={lead.id} lead={lead} onDecide={onDecide} disabled={decide.isPending} />
        )}
      />
    </>
  )
}

export function AcceptedPanel() {
  const leads = useAcceptedLeads()

  return (
    <LeadList
      query={leads}
      empty="You have not accepted any leads yet."
      render={(lead) => <AcceptedLeadCard key={lead.id} lead={lead} />}
    />
  )
}
