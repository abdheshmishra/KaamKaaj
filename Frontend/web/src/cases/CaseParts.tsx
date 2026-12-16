import { useTranslation } from 'react-i18next'
import type { CaseStatus } from '../api/cases'
import styles from './Cases.module.css'

const tone: Record<CaseStatus, string> = {
  Open: styles.open, UnderReview: styles.info, AwaitingInformation: styles.open, Resolved: styles.done, Rejected: styles.closed,
}

/** Case status in the customer's words (AwaitingInformation → "We need more information"); colour is never the only signal. */
export function CaseStatusChip({ status }: { status: CaseStatus }) {
  const { t } = useTranslation()
  return <span className={`${styles.chip} ${tone[status]}`}>{t(`cases.status.${status}`)}</span>
}
