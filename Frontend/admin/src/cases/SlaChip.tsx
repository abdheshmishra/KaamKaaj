import { Chip } from '../components/Chip'
import { ageSince, dateTime, minutesUntil } from '../components/format'

/** Time left to the resolution target, or how late it is. */
export function SlaChip({ dueUtc, overdue, status }: { dueUtc?: string | null; overdue?: boolean; status?: string | null }) {
  if (!dueUtc) return <span className="muted">—</span>
  if (overdue || status === 'Overdue') return <Chip tone="danger">Overdue {ageSince(dueUtc)}</Chip>
  const left = minutesUntil(dueUtc)
  const tone = status === 'AtRisk' || left < 120 ? 'warning' : 'neutral'
  return <span title={dateTime(dueUtc)}><Chip tone={tone}>{left < 60 * 48 ? `${Math.max(0, Math.round(left / 60))} h left` : `${Math.round(left / 1440)} d left`}</Chip></span>
}
