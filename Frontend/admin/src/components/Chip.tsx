import type { ReactNode } from 'react'
import { statusTones } from './statusTones'
import styles from './Chip.module.css'

export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger' | 'brand'

/** A small label; status is never shown by colour alone (the text says it). */
export function Chip({ tone = 'neutral', children }: { tone?: Tone; children: ReactNode }) {
  return <span className={`${styles.chip} ${styles[tone]}`}>{children}</span>
}

const kycTones: Record<string, Tone> = {
  Draft: 'neutral', Submitted: 'info', UnderReview: 'brand', ChangesRequested: 'warning', Approved: 'success', Rejected: 'danger',
}

const kycLabels: Record<string, string> = {
  Draft: 'Draft', Submitted: 'Submitted', UnderReview: 'Under review', ChangesRequested: 'Changes requested', Approved: 'Approved', Rejected: 'Rejected',
}

export function KycStatusChip({ status }: { status?: string | null }) {
  const s = status ?? ''
  return <Chip tone={kycTones[s] ?? 'neutral'}>{kycLabels[s] ?? s}</Chip>
}

export function ActiveChip({ active }: { active?: boolean }) {
  return <Chip tone={active ? 'success' : 'neutral'}>{active ? 'Active' : 'Inactive'}</Chip>
}

/** Any status word, with the shared tone table and readable words ("WorkSubmitted" → "Work submitted"). */
export function StatusChip({ status, label }: { status?: string | null; label?: string }) {
  const s = status ?? ''
  const text = label ?? s.replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/^./, (c) => c.toUpperCase()).replace(/ ([A-Z])/g, (_, c: string) => ` ${c.toLowerCase()}`)
  return <Chip tone={statusTones[s] ?? 'neutral'}>{text || '—'}</Chip>
}
