import { useId, type ReactNode } from 'react'
import { formatLeadDate } from '../../../shared/lib/format'
import { BriefcaseIcon, PinIcon } from '../../../shared/ui/icons'

interface LeadCardProps {
  id: number
  name: string
  createdAt: string
  suburb: string
  postcode: string
  category: string
  /** Extra item at the end of the details row (the price, on accepted leads). */
  extraDetail?: ReactNode
  children: ReactNode
}

/** The card frame shared by both tabs: avatar, name and date, then the details row. */
export function LeadCard({ id, name, createdAt, suburb, postcode, category, extraDetail, children }: LeadCardProps) {
  const titleId = useId()

  return (
    <article className="lead-card" aria-labelledby={titleId}>
      <header className="lead-card__section lead-card__header">
        <Avatar name={name} />
        <div>
          <h2 id={titleId} className="lead-card__name">{name}</h2>
          <time className="lead-card__date" dateTime={createdAt}>{formatLeadDate(createdAt)}</time>
        </div>
      </header>

      <div className="lead-card__section lead-card__details">
        <span className="lead-card__detail"><PinIcon />{suburb} {postcode}</span>
        <span className="lead-card__detail"><BriefcaseIcon />{category}</span>
        <span className="lead-card__detail">Job ID: {id}</span>
        {extraDetail}
      </div>

      {children}
    </article>
  )
}

function Avatar({ name }: { name: string }) {
  const initial = name.trim().charAt(0).toUpperCase()
  // Deterministic per initial, mirroring the orange/grey mix of the design.
  const tone = initial.charCodeAt(0) % 4 === 0 ? 'grey' : 'orange'

  return (
    <span className={`avatar avatar--${tone}`} aria-hidden="true">
      {initial}
    </span>
  )
}
