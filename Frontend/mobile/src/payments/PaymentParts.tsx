import { useTranslation } from 'react-i18next'
import { StatusChip, type Tone } from '../components/BookingParts'
import type { PaymentStatus } from '../api/payments'

const tone: Record<PaymentStatus, Tone> = {
  Pending: 'warning', Paid: 'success', Failed: 'danger', CashMismatch: 'danger', Refunded: 'neutral', PartiallyRefunded: 'info',
}

/** Payment status in plain words; the colour is never the only signal (design system §4). */
export function PaymentChip({ status }: { status: PaymentStatus }) {
  const { t } = useTranslation()
  return <StatusChip label={t(`payStatus.${status}`)} tone={tone[status] ?? 'neutral'} />
}
