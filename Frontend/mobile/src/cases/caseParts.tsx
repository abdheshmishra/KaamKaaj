import { useTranslation } from 'react-i18next'
import type { CaseStatus } from '../api/cases'
import { StatusChip, type Tone } from '../components/BookingParts'

const tone: Record<CaseStatus, Tone> = {
  Open: 'warning', UnderReview: 'info', AwaitingInformation: 'warning', Resolved: 'success', Rejected: 'neutral',
}

/** Case status in the customer's words ("We need more information"); colour is never the only signal. */
export function CaseStatusChip({ status }: { status: CaseStatus }) {
  const { t } = useTranslation()
  return <StatusChip tone={tone[status]} label={t(`cases.status.${status}`)} />
}
