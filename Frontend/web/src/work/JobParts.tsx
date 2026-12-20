import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import type { BookingStatus } from '../api/bookings'
import type { InboxJobRequest, ProviderJobItem } from '../api/work'
import chip from '../booking/StatusChip.module.css'
import { formatDayTime } from '../format/dates'
import { formatMoney } from '../format/format'
import styles from './Work.module.css'

const tone: Record<BookingStatus, 'warning' | 'info' | 'success' | 'danger' | 'neutral'> = {
  Requested: 'warning', Assigned: 'info', Accepted: 'info', WorkerEnRoute: 'info', Arrived: 'info', Inspection: 'info',
  QuotationPending: 'warning', QuotationApproved: 'info', InProgress: 'info', WorkSubmitted: 'info',
  Completed: 'success', Disputed: 'danger', Cancelled: 'neutral', Refunded: 'neutral',
}

/** Booking status in the provider's words (the customer's words live in StatusChip). Never colour alone. */
export function JobStatusChip({ status }: { status: BookingStatus }) {
  const { t } = useTranslation()
  return <span className={`${chip.chip} ${chip[tone[status]]}`}>{t(`jobStatus.${status}`)}</span>
}

/** One booking in a provider list (P-10); opens its detail (P-11). No address or phone in lists (API rule). */
export function JobCard({ job }: { job: ProviderJobItem }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  return (
    <Link className={styles.job} to={`/work/jobs/${job.publicId}`}>
      <div className={styles.jobMain}>
        <p className={styles.jobTitle}>{job.service.name}</p>
        <p className={styles.muted}>
          {job.bookingNumber} · {formatDayTime(job.slotStartUtc, lang)}
          {job.area && <> · {t('work.area', { municipality: job.area.municipality, ward: job.area.wardNo })}</>}
        </p>
        {job.customer && <p className={styles.muted}>{t('work.customer', { name: job.customer.firstName })}</p>}
        {job.member && <p className={styles.muted}>{t('work.member', { name: job.member.firstName })}</p>}
        {job.needsAction && <p className={styles.due}>{t(`company.needsAction.${job.needsAction}`, { defaultValue: '' })}</p>}
        {job.status === 'Requested' && job.responseDueAtUtc && (
          <p className={styles.due}>{t('work.answerBy', { time: formatDayTime(job.responseDueAtUtc, lang) })}</p>
        )}
      </div>
      <div className={styles.jobSide}>
        <JobStatusChip status={job.status} />
        {job.amount !== null && <span className={styles.amount}>{formatMoney(job.amount, lang)}</span>}
      </div>
    </Link>
  )
}

/** One open quote request in the inbox; opens it to answer (P-11). */
export function RequestCard({ request }: { request: InboxJobRequest }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  return (
    <Link className={styles.job} to={`/work/requests/${request.publicId}`}>
      <div className={styles.jobMain}>
        <p className={styles.jobTitle}>{request.service.name}</p>
        <p className={styles.muted}>
          {t('work.quoteRequest')}
          {request.area && <> · {t('work.area', { municipality: request.area.municipality, ward: request.area.wardNo })}</>}
        </p>
        {request.expiresAtUtc && <p className={styles.due}>{t('work.openUntil', { time: formatDayTime(request.expiresAtUtc, lang) })}</p>}
      </div>
      <div className={styles.jobSide}>
        <span className={`${chip.chip} ${chip[request.myResponse === 'Pending' ? 'warning' : 'info']}`}>
          {t(`work.response.${request.myResponse}`, { defaultValue: request.myResponse })}
        </span>
        {request.budgetMax !== null && <span className={styles.muted}>{t('work.budget', { money: formatMoney(request.budgetMax, lang) })}</span>}
      </div>
    </Link>
  )
}
