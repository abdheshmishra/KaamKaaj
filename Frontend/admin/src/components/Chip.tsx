import type { ReactNode } from 'react'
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
