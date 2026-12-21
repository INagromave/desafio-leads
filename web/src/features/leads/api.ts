import { request } from '../../shared/api/client'

/** A lead waiting for a decision. The API keeps the contact details hidden until it is accepted. */
export interface InvitedLead {
  id: number
  contactFirstName: string
  createdAt: string
  suburb: string
  postcode: string
  category: string
  description: string
  price: number
  currency: string
}

/** An accepted lead; `price` is the amount actually charged (discount already applied). */
export interface AcceptedLead {
  id: number
  contactFullName: string
  contactPhoneNumber: string
  contactEmail: string
  createdAt: string
  suburb: string
  postcode: string
  category: string
  description: string
  price: number
  currency: string
}

export type LeadDecision = 'accept' | 'decline'

/** `null` asks for the first page, and as `nextCursor` means there are no more. */
export type Cursor = string | null

export interface Page<T> {
  items: T[]
  nextCursor: Cursor
}

const pageOf = <T>(path: string, cursor: Cursor) =>
  request<Page<T>>(cursor === null ? path : `${path}?cursor=${encodeURIComponent(cursor)}`)

export const leadsApi = {
  invited: (cursor: Cursor) => pageOf<InvitedLead>('/api/leads/invited', cursor),
  accepted: (cursor: Cursor) => pageOf<AcceptedLead>('/api/leads/accepted', cursor),
  decide: (id: number, decision: LeadDecision) =>
    request<void>(`/api/leads/${id}/${decision}`, { method: 'POST' }),
}
