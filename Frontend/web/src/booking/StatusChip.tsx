import { useTranslation } from 'react-i18next'
import type { BookingStatus } from '../api/bookings'
import styles from './StatusChip.module.css'

const tone: Record<BookingStatus, 'warning' | 'info' | 'success' | 'danger' | 'neutral'> = {
  Requested: 'warning', Assigned: 'info', Accepted: 'info', WorkerEnRoute: 'info', Arrived: 'info', Inspection: 'info',
  QuotationPending: 'warning', QuotationApproved: 'info', InProgress: 'info', WorkSubmitted: 'warning',
  Completed: 'success', Disputed: 'danger', Cancelled: 'neutral', Refunded: 'neutral',
}

/** Booking status with the customer's words and a colour that is never the only signal (DESIGN_SYSTEM §4). */
export function StatusChip({ status }: { status: BookingStatus }) {
  const { t } = useTranslation()
  return <span className={`${styles.chip} ${styles[tone[status]]}`}>{t(`bookingStatus.${status}`)}</span>
}
