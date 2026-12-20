import { useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { bookingsApi, type BookingDetail, type TimelineItem } from '../api/bookings'
import { Button } from '../components/Button'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useNow } from '../account/useNow'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import { formatMoney, formatTime } from '../format/format'
import { localDigits } from '../i18n'
import { formatWait } from '../account/phone'
import styles from './BookingDetail.module.css'

/**
 * A one-time code the customer shows the provider: arrival (on the way) or completion (work submitted). It is
 * shown only to the customer, expires, and a new one can be asked for (FR-AUTH-002, FR-BKF-013).
 */
export function BookingCodeCard({ bookingId, purpose }: { bookingId: string; purpose: 'arrival' | 'completion' }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const now = useNow()
  const queryClient = useQueryClient()
  const key = ['booking-code', bookingId, purpose]
  const code = useQuery({ queryKey: key, queryFn: () => bookingsApi.code(bookingId, purpose) })
  const renew = useMutation({
    mutationFn: () => bookingsApi.newCode(bookingId, purpose),
    onSuccess: (fresh) => queryClient.setQueryData(key, fresh),
  })

  if (code.isPending) return <LoadingState />
  if (code.isError) return <ErrorState error={code.error} onRetry={() => void code.refetch()} />
  const expiresAt = code.data.expiresAtUtc ? Date.parse(code.data.expiresAtUtc) : null
  const left = expiresAt === null ? null : Math.max(0, Math.round((expiresAt - now) / 1000))
  const expired = left === 0
  return (
    <div className={styles.code}>
      <p className={styles.codeLabel}>{t(`codes.${purpose}.title`)}</p>
      {code.data.code && !expired
        ? <p className={styles.codeValue} aria-label={code.data.code.split('').join(' ')}>{localDigits(code.data.code, i18n.language)}</p>
        : <p>{t('codes.expired')}</p>}
      {left !== null && !expired && <p className={formStyles.helper}>{t('codes.expiresIn', { time: localDigits(formatWait(left), i18n.language) })}</p>}
      {!online && <p className={formStyles.helper}>{t('codes.offline')}</p>}
      <p>{t(`codes.${purpose}.share`)}</p>
      <Button variant="secondary" disabled={!online || renew.isPending} onClick={() => renew.mutate()}>{t('codes.newCode')}</Button>
      {renew.isError && <p className={formStyles.error} role="alert">{errorText(t, renew.error)}</p>}
    </div>
  )
}

/** Photos on a booking through short-lived signed links (NFR-SEC-005). */
export function BookingPhotos({ fileIds, label }: { fileIds: string[]; label: string }) {
  const links = useQueries({
    queries: fileIds.map((fileId) => ({ queryKey: ['file-link', fileId], queryFn: () => bookingsApi.viewLink(fileId), staleTime: 4 * 60_000 })),
  })
  if (fileIds.length === 0) return null
  return (
    <ul className={styles.photos} aria-label={label}>
      {links.map((link, i) => (
        <li key={fileIds[i]}>
          {link.data
            ? <a href={link.data.url} target="_blank" rel="noreferrer"><img src={link.data.url} alt="" className={styles.photo} /></a>
            : <span className={styles.photo} aria-hidden="true" />}
        </li>
      ))}
    </ul>
  )
}

const knownActions = new Set(['create', 'accept', 'reject', 'assign', 'reassign', 'start-travel', 'verify-arrival',
  'start-work', 'submit-work', 'verify-completion', 'confirm-completion', 'report-problem', 'expire', 'cancel',
  'cancel-unassigned', 'submit-quote', 'approve-quote', 'reject-quote', 'start-inspection'])

/** What happened, when, and by whom ("You", "Provider", "Support", "System"). */
export function Timeline({ items, viewer = 'customer' }: { items: TimelineItem[]; viewer?: 'customer' | 'provider' }) {
  const { t, i18n } = useTranslation()
  const mine = (customer: boolean) => (customer === (viewer === 'customer') ? t('timeline.you') : customer ? t('jobs.customer') : t('timeline.provider'))
  const who = (role: string) => role === 'Customer' ? mine(true)
    : role === 'Support' || role === 'Admin' ? t('timeline.support') : role === 'System' ? t('timeline.system') : mine(false)
  return (
    <ol className={styles.timeline}>
      {items.map((item, i) => (
        <li key={`${item.occurredAtUtc}-${i}`} aria-current={i === items.length - 1 ? 'step' : undefined}>
          <span className={styles.when}>{formatDayTime(item.occurredAtUtc, i18n.language)}</span>
          <span>
            <strong>{knownActions.has(item.action) ? t(`timeline.action.${item.action}`) : t(`bookingStatus.${item.toStatus}`)}</strong>
            {' · '}{who(item.actorRole)}
            {item.reasonLabel && <><br /><span className={formStyles.helper}>{item.reasonLabel}</span></>}
          </span>
        </li>
      ))}
    </ol>
  )
}

/** The single next step for the customer, by status (C-15 table). Quote, payment and review steps join later. */
export function NextStep({ booking, timeline }: { booking: BookingDetail; timeline: TimelineItem[] }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const name = booking.provider.displayName
  const last = timeline.at(-1)
  switch (booking.status) {
    case 'Requested':
      return <p>{booking.responseDueAtUtc
        ? t('next.requested', { name, time: formatDayTime(booking.responseDueAtUtc, lang) })
        : t('next.requestedNoTime', { name })}</p>
    case 'Assigned': return <p>{t('next.assigned', { name })}</p>
    case 'Accepted': return <p>{t('next.accepted', { name })}</p>
    case 'QuotationApproved': return <p>{t('next.quoteApproved', { name, when: formatDayTime(booking.slotStartUtc, lang) })}</p>
    case 'WorkerEnRoute': return <><p>{t('next.enRoute', { name })}</p><BookingCodeCard bookingId={booking.publicId} purpose="arrival" /></>
    case 'Arrived': return <p>{t('next.arrived', { name })}</p>
    case 'Inspection': return <p>{t('next.inspection', { name })}</p>
    case 'QuotationPending': return <p>{t('next.quotePending')}</p>
    case 'InProgress': return <p>{t('next.inProgress', { name })}</p>
    case 'WorkSubmitted': return <p>{t('next.workSubmitted', { name })}</p>
    case 'Completed': return <p>{t('next.completed', { when: booking.completedAtUtc ? formatDayTime(booking.completedAtUtc, lang) : '' })}</p>
    case 'Disputed': return <p>{t('next.disputed')}</p>
    case 'Refunded': return <p>{t('next.refunded')}</p>
    case 'Cancelled': {
      const c = booking.cancellation
      const why = last?.action === 'reject' ? t('next.rejected', { name })
        : last?.action === 'expire' ? t('next.expired')
          : t('next.cancelledBy', { who: c?.byRole === 'Customer' ? t('timeline.you') : c?.byRole === 'System' ? t('timeline.system') : name })
      return (
        <>
          <p>{why}{c?.reasonLabel ? ` — ${c.reasonLabel}` : ''}</p>
          {c?.fee ? <p>{t('next.feeDue', { money: formatMoney(c.fee, lang), time: formatTime(c.cancelledAtUtc, lang) })}</p> : null}
        </>
      )
    }
  }
}
