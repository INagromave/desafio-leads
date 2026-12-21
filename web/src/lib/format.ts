/**
 * "January 4 @ 2:37 pm" for dates in the current year, "September 5 2018 @ 10:36 am" otherwise,
 * as on the cards of the design. Uses the browser's time zone unless one is given.
 */
export function formatLeadDate(iso: string, now: Date = new Date(), timeZone?: string): string {
  const zone = timeZone === undefined ? {} : { timeZone }
  const date = new Date(iso)

  const parts = (value: Date) =>
    Object.fromEntries(
      new Intl.DateTimeFormat('en-US', {
        ...zone,
        year: 'numeric',
        month: 'long',
        day: 'numeric',
        hour: 'numeric',
        minute: '2-digit',
        hour12: true,
      })
        .formatToParts(value)
        .map((part) => [part.type, part.value]),
    )

  const { year, month, day, hour, minute, dayPeriod } = parts(date)
  const sameYear = year === parts(now).year
  const time = `${hour}:${minute} ${dayPeriod?.toLowerCase()}`

  return sameYear ? `${month} ${day} @ ${time}` : `${month} ${day} ${year} @ ${time}`
}

export function formatPrice(amount: number, currency: string): string {
  return new Intl.NumberFormat('en-US', { style: 'currency', currency }).format(amount)
}
