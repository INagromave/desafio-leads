import { useState, type ReactNode } from 'react'
import type { LeadDecision } from './api/leads'
import { AcceptedLeadCard } from './components/AcceptedLeadCard'
import { InvitedLeadCard } from './components/InvitedLeadCard'
import { panelId, tabId } from './components/tabIds'
import { Tabs, type TabItem } from './components/Tabs'
import { useAcceptedLeads, useDecideLead, useInvitedLeads } from './hooks/useLeads'

type TabKey = 'invited' | 'accepted'

const TABS: readonly TabItem<TabKey>[] = [
  { id: 'invited', label: 'Invited' },
  { id: 'accepted', label: 'Accepted' },
]

export function App() {
  const [tab, setTab] = useState<TabKey>('invited')

  return (
    <main className="app">
      <Tabs tabs={TABS} selected={tab} onSelect={setTab} label="Leads" />
      <section id={panelId(tab)} role="tabpanel" aria-labelledby={tabId(tab)} className="panel">
        {tab === 'invited' ? <InvitedPanel /> : <AcceptedPanel />}
      </section>
    </main>
  )
}

function InvitedPanel() {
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

function AcceptedPanel() {
  const leads = useAcceptedLeads()

  return (
    <LeadList
      query={leads}
      empty="You have not accepted any leads yet."
      render={(lead) => <AcceptedLeadCard key={lead.id} lead={lead} />}
    />
  )
}

interface LeadListProps<T> {
  query: {
    data: T[] | undefined
    error: Error | null
    isPending: boolean
    refetch: () => unknown
    hasNextPage: boolean
    isFetchingNextPage: boolean
    fetchNextPage: () => unknown
  }
  empty: string
  render: (item: T) => ReactNode
}

function LeadList<T>({ query, empty, render }: LeadListProps<T>) {
  if (query.isPending) {
    return <p className="status" role="status">Loading leads…</p>
  }

  // After a failed refresh the leads already loaded stay on screen, below the error.
  return (
    <>
      {query.error && (
        <div className="banner banner--error" role="alert">
          <span>Could not load the leads: {query.error.message}</span>
          <button type="button" className="button button--secondary" onClick={() => query.refetch()}>
            Try again
          </button>
        </div>
      )}

      {query.data?.length === 0 && !query.hasNextPage && <p className="status">{empty}</p>}

      <div className="lead-list">{query.data?.map(render)}</div>

      {query.hasNextPage && (
        <div className="load-more">
          <button
            type="button"
            className="button button--secondary"
            disabled={query.isFetchingNextPage}
            onClick={() => query.fetchNextPage()}
          >
            Load more
          </button>
        </div>
      )}
    </>
  )
}
