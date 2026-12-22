import { useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Image, Linking, Pressable, StyleSheet, View } from 'react-native'
import { bookingsApi, type BookingDetail, type BookingStatus, type TimelineItem } from '../api/bookings'
import { localDigits } from '../i18n'
import { errorText } from '../lib/errorText'
import { formatDayTime, formatMoney, formatTime } from '../lib/format'
import { formatWait } from '../lib/phone'
import { useNow } from '../lib/useNow'
import { useOnline } from '../lib/useOnline'
import { color, radius, space } from '../theme'
import { AppText } from './AppText'
import { Button } from './Button'
import { ErrorState, LoadingState } from './States'

export type Tone = 'warning' | 'info' | 'success' | 'danger' | 'neutral'
const tone: Record<BookingStatus, Tone> = {
  Requested: 'warning', Assigned: 'info', Accepted: 'info', WorkerEnRoute: 'info', Arrived: 'info', Inspection: 'info',
  QuotationPending: 'warning', QuotationApproved: 'info', InProgress: 'info', WorkSubmitted: 'warning',
  Completed: 'success', Disputed: 'danger', Cancelled: 'neutral', Refunded: 'neutral',
}
const chipColors: Record<Tone, { bg: string; fg: string }> = {
  warning: { bg: color.warningSubtle, fg: color.warning },
  info: { bg: color.infoSubtle, fg: color.info },
  success: { bg: color.successSubtle, fg: color.success },
  danger: { bg: color.dangerSubtle, fg: color.danger },
  neutral: { bg: color.bg, fg: color.textMuted },
}

/** A status in the customer's words, on a colour that is never the only signal (design system §4). */
export function StatusChip({ status, label, tone: toneOverride }: { status?: BookingStatus; label?: string; tone?: Tone }) {
  const { t } = useTranslation()
  const c = chipColors[toneOverride ?? (status ? tone[status] : 'neutral')]
  return (
    <View style={[styles.chip, { backgroundColor: c.bg }]}>
      <AppText variant="caption" style={{ color: c.fg, fontWeight: '600' }}>{label ?? t(`bookingStatus.${status}`)}</AppText>
    </View>
  )
}

/**
 * A one-time code the customer shows the provider: arrival (on the way) or completion (work handed in). Shown only
 * to the customer, it expires, and a new one can be asked for (FR-AUTH-002, FR-BKF-013).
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
    <View style={styles.code} testID={`code-${purpose}`}>
      <AppText variant="bodyStrong">{t(`codes.${purpose}.title`)}</AppText>
      {code.data.code && !expired
        ? <AppText style={styles.codeValue} accessibilityLabel={code.data.code.split('').join(' ')} selectable>
            {localDigits(code.data.code, i18n.language)}</AppText>
        : <AppText>{t('codes.expired')}</AppText>}
      {left !== null && !expired && (
        <AppText variant="small" tone="muted">{t('codes.expiresIn', { time: localDigits(formatWait(left), i18n.language) })}</AppText>
      )}
      {!online && <AppText variant="small" tone="muted">{t('codes.offline')}</AppText>}
      <AppText>{t(`codes.${purpose}.share`)}</AppText>
      <Button variant="secondary" label={t('codes.newCode')} disabled={!online} busy={renew.isPending} onPress={() => renew.mutate()} />
      {renew.isError && <AppText tone="danger" accessibilityRole="alert">{errorText(t, renew.error)}</AppText>}
    </View>
  )
}

/** Photos on a booking through short-lived signed links (NFR-SEC-005); tap one to open it full size. */
export function BookingPhotos({ fileIds, label }: { fileIds: string[]; label: string }) {
  const links = useQueries({
    queries: fileIds.map((fileId) => ({ queryKey: ['file-link', fileId], queryFn: () => bookingsApi.viewLink(fileId), staleTime: 4 * 60_000 })),
  })
  if (fileIds.length === 0) return null
  return (
    <View style={styles.photos} accessibilityLabel={label}>
      {links.map((link, i) => (
        <Pressable key={fileIds[i]} accessibilityRole="imagebutton" accessibilityLabel={`${label} ${i + 1}`}
          disabled={!link.data} onPress={() => link.data && void Linking.openURL(link.data.url)}>
          {link.data
            ? <Image source={{ uri: link.data.url }} style={styles.photo} accessibilityIgnoresInvertColors />
            : <View style={styles.photo} />}
        </Pressable>
      ))}
    </View>
  )
}

const knownActions = new Set(['create', 'accept', 'reject', 'assign', 'reassign', 'start-travel', 'verify-arrival',
  'start-work', 'submit-work', 'verify-completion', 'confirm-completion', 'report-problem', 'expire', 'cancel',
  'cancel-unassigned', 'submit-quote', 'approve-quote', 'reject-quote', 'start-inspection'])

/** What happened, when, and by whom ("You", "Provider" / "Customer", "Support", "System"); the newest step is marked. */
export function Timeline({ items, viewer = 'customer' }: { items: TimelineItem[]; viewer?: 'customer' | 'provider' }) {
  const { t, i18n } = useTranslation()
  const mine = (customer: boolean) => (customer === (viewer === 'customer') ? t('timeline.you') : customer ? t('jobs.customer') : t('timeline.provider'))
  const who = (role: string) => role === 'Customer' ? mine(true)
    : role === 'Support' || role === 'Admin' ? t('timeline.support') : role === 'System' ? t('timeline.system') : mine(false)
  return (
    <View testID="timeline">
      {items.map((item, i) => {
        const last = i === items.length - 1
        return (
          <View key={`${item.occurredAtUtc}-${i}`} style={styles.step}>
            <View style={styles.rail}>
              <View style={[styles.dot, last && styles.dotNow]} />
              {!last && <View style={styles.line} />}
            </View>
            <View style={styles.stepText}>
              <AppText variant="bodyStrong">
                {knownActions.has(item.action) ? t(`timeline.action.${item.action}`) : t(`bookingStatus.${item.toStatus}`)}
                <AppText tone="muted"> · {who(item.actorRole)}</AppText>
              </AppText>
              <AppText variant="small" tone="muted">{formatDayTime(item.occurredAtUtc, i18n.language)}</AppText>
              {item.reasonLabel && <AppText variant="small">{item.reasonLabel}</AppText>}
            </View>
          </View>
        )
      })}
    </View>
  )
}

/** The one next step for the customer, by status (C-15 table). */
export function NextStep({ booking, timeline }: { booking: BookingDetail; timeline: TimelineItem[] }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const name = booking.provider.displayName
  const last = timeline.at(-1)
  const text = (() => {
    switch (booking.status) {
      case 'Requested':
        return booking.responseDueAtUtc
          ? t('next.requested', { name, time: formatDayTime(booking.responseDueAtUtc, lang) })
          : t('next.requestedNoTime', { name })
      case 'Assigned': return t('next.assigned', { name })
      case 'Accepted': return t('next.accepted', { name })
      case 'QuotationApproved': return t('next.quoteApproved', { name, when: formatDayTime(booking.slotStartUtc, lang) })
      case 'WorkerEnRoute': return t('next.enRoute', { name })
      case 'Arrived': return t('next.arrived', { name })
      case 'Inspection': return t('next.inspection', { name })
      case 'QuotationPending': return t('next.quotePending')
      case 'InProgress': return t('next.inProgress', { name })
      case 'WorkSubmitted': return t('next.workSubmitted', { name })
      case 'Completed': return t('next.completed', { when: booking.completedAtUtc ? formatDayTime(booking.completedAtUtc, lang) : '' })
      case 'Disputed': return t('next.disputed')
      case 'Refunded': return t('next.refunded')
      case 'Cancelled': {
        const c = booking.cancellation
        const why = last?.action === 'reject' ? t('next.rejected', { name })
          : last?.action === 'expire' ? t('next.expired')
            : t('next.cancelledBy', { who: c?.byRole === 'Customer' ? t('timeline.you') : c?.byRole === 'System' ? t('timeline.system') : name })
        return `${why}${c?.reasonLabel ? ` — ${c.reasonLabel}` : ''}`
      }
    }
  })()
  const fee = booking.status === 'Cancelled' && booking.cancellation?.fee ? booking.cancellation : null
  return (
    <>
      <AppText testID="next-step">{text}</AppText>
      {fee && <AppText>{t('next.feeDue', { money: formatMoney(fee.fee!, lang), time: formatTime(fee.cancelledAtUtc, lang) })}</AppText>}
      {booking.status === 'WorkerEnRoute' && <BookingCodeCard bookingId={booking.publicId} purpose="arrival" />}
    </>
  )
}

const styles = StyleSheet.create({
  chip: { alignSelf: 'flex-start', paddingHorizontal: space[2], paddingVertical: 2, borderRadius: radius.full },
  code: { gap: space[2], padding: space[4], borderRadius: radius.md, backgroundColor: color.primarySubtle,
    borderWidth: 1, borderColor: color.primary },
  codeValue: { fontSize: 34, lineHeight: 42, letterSpacing: 8, fontWeight: '700', color: color.primary },
  photos: { flexDirection: 'row', flexWrap: 'wrap', gap: space[2] },
  photo: { width: 96, height: 96, borderRadius: radius.sm, backgroundColor: color.bg },
  step: { flexDirection: 'row', gap: space[3] },
  rail: { width: 14, alignItems: 'center' },
  dot: { width: 12, height: 12, borderRadius: 6, marginTop: 5, backgroundColor: color.border },
  dotNow: { backgroundColor: color.primary },
  line: { flex: 1, width: 2, backgroundColor: color.border, marginVertical: 2 },
  stepText: { flex: 1, gap: 2, paddingBottom: space[3] },
})
