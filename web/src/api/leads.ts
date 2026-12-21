import { request } from './client'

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

export const leadsApi = {
  invited: () => request<InvitedLead[]>('/api/leads/invited'),
  accepted: () => request<AcceptedLead[]>('/api/leads/accepted'),
  decide: (id: number, decision: LeadDecision) =>
    request<void>(`/api/leads/${id}/${decision}`, { method: 'POST' }),
}
