import { useState } from 'react'
import { AcceptedPanel, InvitedPanel } from '../features/leads'
import { panelId, tabId } from '../shared/ui/tabIds'
import { Tabs, type TabItem } from '../shared/ui/Tabs'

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
