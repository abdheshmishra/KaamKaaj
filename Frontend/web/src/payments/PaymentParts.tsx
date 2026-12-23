import { useTranslation } from 'react-i18next'
import type { PaymentStatus } from '../api/payments'
import chip from '../booking/StatusChip.module.css'

const tone: Record<PaymentStatus, 'warning' | 'info' | 'success' | 'danger' | 'neutral'> = {
  Pending: 'warning', Paid: 'success', Failed: 'danger', CashMismatch: 'danger', Refunded: 'neutral', PartiallyRefunded: 'info',
}

/** Payment status in the customer's words; the colour is never the only signal (DESIGN_SYSTEM §4). */
export function PaymentChip({ status }: { status: PaymentStatus }) {
  const { t } = useTranslation()
  return <span className={`${chip.chip} ${chip[tone[status] ?? 'neutral']}`}>{t(`payStatus.${status}`)}</span>
}
