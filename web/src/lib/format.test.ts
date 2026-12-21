import { describe, expect, it } from 'vitest'
import { formatLeadDate, formatPrice } from './format'

const now = new Date('2026-06-01T12:00:00Z')

describe('formatLeadDate', () => {
  it('omits the year for dates in the current year', () => {
    expect(formatLeadDate('2026-01-04T14:37:00Z', now, 'UTC')).toBe('January 4 @ 2:37 pm')
  })

  it('shows the year, without a comma, for other years', () => {
    expect(formatLeadDate('2018-09-05T10:36:00Z', now, 'UTC')).toBe('September 5 2018 @ 10:36 am')
  })

  it('renders in the given time zone', () => {
    expect(formatLeadDate('2026-01-04T03:37:00Z', now, 'Australia/Sydney')).toBe('January 4 @ 2:37 pm')
  })

  it('compares the year in the same time zone as the date', () => {
    // 31 Dec 2025 23:30 UTC is already 2026 in Sydney.
    expect(formatLeadDate('2025-12-31T23:30:00Z', now, 'Australia/Sydney')).toBe('January 1 @ 10:30 am')
  })
})

describe('formatPrice', () => {
  it('formats dollars with cents', () => {
    expect(formatPrice(62, 'USD')).toBe('$62.00')
    expect(formatPrice(675, 'USD')).toBe('$675.00')
    expect(formatPrice(1111.1, 'USD')).toBe('$1,111.10')
  })
})
