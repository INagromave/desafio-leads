import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AcceptedLead, InvitedLead } from '../features/leads'
import { App } from './App'

const bill: InvitedLead = {
  id: 5577421,
  contactFirstName: 'Bill',
  createdAt: '2026-01-04T14:37:00Z',
  suburb: 'Yanderra',
  postcode: '2574',
  category: 'Painters',
  description: 'Need to paint 2 aluminum windows and a sliding glass door',
  price: 62,
  currency: 'USD',
}

const craig: InvitedLead = {
  ...bill,
  id: 5588872,
  contactFirstName: 'Craig',
  createdAt: '2026-01-04T13:15:00Z',
  suburb: 'Woolooware',
  postcode: '2230',
  category: 'Interior Painters',
  description: 'internal walls 3 colours',
  price: 49,
}

const pete: AcceptedLead = {
  id: 5141895,
  contactFullName: 'Pete',
  contactPhoneNumber: '0412345678',
  contactEmail: 'fake@mailinator.com',
  createdAt: '2018-09-05T10:36:00Z',
  suburb: 'Carramar',
  postcode: '6031',
  category: 'General Building Work',
  description: 'Plaster exposed brick walls (see photos).',
  price: 26,
  currency: 'USD',
}

/** In-memory stand-in for the API, with the same routes and status codes. */
function fakeApi({ pageSize = 20 } = {}) {
  const state = {
    invited: [bill, craig],
    accepted: [pete],
    failNextDecision: undefined as number | undefined,
    failReads: false,
  }
  const calls: string[] = []

  const json = (body: unknown, status = 200) =>
    new Response(JSON.stringify(body), {
      status,
      headers: { 'content-type': status >= 400 ? 'application/problem+json' : 'application/json' },
    })

  const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input)
    const method = init?.method ?? 'GET'
    calls.push(`${method} ${url}`)

    if (method === 'GET') {
      if (state.failReads) return json({ status: 503, detail: 'Database unavailable.' }, 503)
      const { pathname, searchParams } = new URL(url, 'http://test')
      const leads: { id: number }[] = pathname === '/api/leads/invited' ? state.invited : state.accepted
      // The fake cursor is the last id seen.
      const cursor = searchParams.get('cursor')
      const start = cursor === null ? 0 : leads.findIndex((lead) => lead.id === Number(cursor)) + 1
      const items = leads.slice(start, start + pageSize)
      const hasMore = start + pageSize < leads.length
      return json({ items, nextCursor: hasMore ? String(items.at(-1)?.id) : null })
    }

    const match = /^\/api\/leads\/(\d+)\/(accept|decline)$/.exec(url)
    if (method === 'POST' && match) {
      if (state.failNextDecision !== undefined) {
        const status = state.failNextDecision
        state.failNextDecision = undefined
        return json({ status, detail: 'Lead 5577421 is already declined.', code: 'Lead.NotPending' }, status)
      }
      const id = Number(match[1])
      const lead = state.invited.find((item) => item.id === id)
      state.invited = state.invited.filter((item) => item.id !== id)
      if (lead && match[2] === 'accept') {
        state.accepted = [
          {
            ...lead,
            contactFullName: `${lead.contactFirstName} Turner`,
            contactPhoneNumber: '0400111222',
            contactEmail: 'bill.turner@mailinator.com',
          },
          ...state.accepted,
        ]
      }
      return new Response(null, { status: 204 })
    }

    return json({ status: 404 }, 404)
  })

  vi.stubGlobal('fetch', fetchMock)
  return { state, calls }
}

function renderApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <App />
    </QueryClientProvider>,
  )
}

const card = (name: string) => screen.getByRole('article', { name })

describe('App', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-06-01T12:00:00Z'))
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  it('shows the invited leads as cards with every field of the design', async () => {
    fakeApi()
    renderApp()

    const billCard = await screen.findByRole('article', { name: 'Bill' })
    const inBill = within(billCard)
    expect(inBill.getByText('January 4 @ 2:37 pm')).toBeInTheDocument()
    expect(inBill.getByText('Yanderra 2574')).toBeInTheDocument()
    expect(inBill.getByText('Painters')).toBeInTheDocument()
    expect(inBill.getByText('Job ID: 5577421')).toBeInTheDocument()
    expect(inBill.getByText('Need to paint 2 aluminum windows and a sliding glass door')).toBeInTheDocument()
    expect(inBill.getByText('$62.00')).toBeInTheDocument()
    expect(inBill.getByRole('button', { name: 'Accept' })).toBeEnabled()
    expect(inBill.getByRole('button', { name: 'Decline' })).toBeEnabled()
    expect(card('Craig')).toBeInTheDocument()
  })

  it('accepting removes the card and the lead shows up in Accepted with contact details', async () => {
    const api = fakeApi()
    const user = userEvent.setup()
    renderApp()

    await user.click(within(await screen.findByRole('article', { name: 'Bill' })).getByRole('button', { name: 'Accept' }))

    await waitFor(() => expect(screen.queryByRole('article', { name: 'Bill' })).not.toBeInTheDocument())
    expect(api.calls).toContain('POST /api/leads/5577421/accept')

    await user.click(screen.getByRole('tab', { name: 'Accepted' }))
    const accepted = await screen.findByRole('article', { name: 'Bill Turner' })
    expect(within(accepted).getByRole('link', { name: '0400111222' })).toHaveAttribute('href', 'tel:0400111222')
    expect(within(accepted).getByRole('link', { name: 'bill.turner@mailinator.com' })).toHaveAttribute(
      'href',
      'mailto:bill.turner@mailinator.com',
    )
    expect(within(accepted).getByText('$62.00 Lead Invitation')).toBeInTheDocument()
    expect(within(card('Pete')).getByText('September 5 2018 @ 10:36 am')).toBeInTheDocument()
  })

  it('declining removes the card without adding it to Accepted', async () => {
    const api = fakeApi()
    const user = userEvent.setup()
    renderApp()

    await user.click(within(await screen.findByRole('article', { name: 'Craig' })).getByRole('button', { name: 'Decline' }))

    await waitFor(() => expect(screen.queryByRole('article', { name: 'Craig' })).not.toBeInTheDocument())
    expect(api.calls).toContain('POST /api/leads/5588872/decline')

    await user.click(screen.getByRole('tab', { name: 'Accepted' }))
    await screen.findByRole('article', { name: 'Pete' })
    expect(screen.queryByRole('article', { name: /Craig/ })).not.toBeInTheDocument()
  })

  it('when the API refuses, the card comes back and the reason is shown', async () => {
    const api = fakeApi()
    api.state.failNextDecision = 409
    const user = userEvent.setup()
    renderApp()

    await user.click(within(await screen.findByRole('article', { name: 'Bill' })).getByRole('button', { name: 'Accept' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Lead 5577421 is already declined.')
    expect(card('Bill')).toBeInTheDocument()
  })

  it('tabs follow the ARIA pattern and switch with the arrow keys', async () => {
    fakeApi()
    const user = userEvent.setup()
    renderApp()

    const invited = screen.getByRole('tab', { name: 'Invited' })
    expect(invited).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tabpanel', { name: 'Invited' })).toBeInTheDocument()

    invited.focus()
    await user.keyboard('{ArrowRight}')

    const accepted = screen.getByRole('tab', { name: 'Accepted' })
    expect(accepted).toHaveAttribute('aria-selected', 'true')
    expect(accepted).toHaveFocus()
    expect(await screen.findByRole('tabpanel', { name: 'Accepted' })).toBeInTheDocument()
  })

  it('loads the next page on demand and hides the button on the last one', async () => {
    const api = fakeApi({ pageSize: 1 })
    const user = userEvent.setup()
    renderApp()

    await screen.findByRole('article', { name: 'Bill' })
    expect(screen.queryByRole('article', { name: 'Craig' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Load more' }))

    expect(await screen.findByRole('article', { name: 'Craig' })).toBeInTheDocument()
    expect(card('Bill')).toBeInTheDocument()
    expect(api.calls).toContain('GET /api/leads/invited?cursor=5577421')
    expect(screen.queryByRole('button', { name: 'Load more' })).not.toBeInTheDocument()
  })

  it('keeps the loaded cards when a refresh fails', async () => {
    const api = fakeApi()
    const user = userEvent.setup()
    renderApp()

    const billCard = await screen.findByRole('article', { name: 'Bill' })
    api.state.failReads = true
    await user.click(within(billCard).getByRole('button', { name: 'Decline' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Database unavailable.')
    expect(card('Craig')).toBeInTheDocument()
    expect(screen.queryByRole('article', { name: 'Bill' })).not.toBeInTheDocument()
  })

  it('shows a retry when the list cannot be loaded', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response('oops', { status: 500 })))
    renderApp()

    expect(await screen.findByRole('alert')).toHaveTextContent('Request failed with status 500.')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })
})
