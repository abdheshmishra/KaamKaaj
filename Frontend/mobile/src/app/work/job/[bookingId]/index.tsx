import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useFocusEffect, useLocalSearchParams } from 'expo-router'
import { useWatchBooking } from '../../../../realtime/useLive'
import { useCallback, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Linking, StyleSheet, View } from 'react-native'
import { bookingsApi } from '../../../../api/bookings'
import { catalogApi } from '../../../../api/catalog'
import { ApiError, newIdempotencyKey } from '../../../../api/client'
import { isMainPrice, isPending, quotesApi, type BookingQuoteThread } from '../../../../api/quotes'
import { cancelReasons, rejectReasons, workApi, type ProviderJobDetail } from '../../../../api/work'
import { useMe } from '../../../../auth/useMe'
import { AppText } from '../../../../components/AppText'
import { Banner } from '../../../../components/Banner'
import { BookingPhotos, Timeline } from '../../../../components/BookingParts'
import { Button } from '../../../../components/Button'
import { ConfirmBox } from '../../../../components/ConfirmBox'
import { Fact, Section } from '../../../../components/Section'
import { Screen } from '../../../../components/Screen'
import { SignedInOnly } from '../../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../../components/States'
import { localDigits } from '../../../../i18n'
import { flash, jobFlashKey, type JobFlash } from '../../../../lib/flash'
import { formatDayTime, formatMoney, formatNumber, formatTime } from '../../../../lib/format'
import { PaymentChip } from '../../../../payments/PaymentParts'
import { openInMaps } from '../../../../lib/maps'
import { useNow } from '../../../../lib/useNow'
import { useOnline } from '../../../../lib/useOnline'
import { QuoteChip, QuoteView, VersionHistory } from '../../../../quotes/quoteParts'
import { color, space } from '../../../../theme'
import { JobStatusChip, ReasonPicker } from '../../../../work/jobParts'
import { isConflict, jobErrorText } from '../../../../work/jobErrorText'
import { NextJobStep } from '../../../../work/JobSteps'
import { jobKey, jobQuotesKey } from '../../../../work/queryKeys'
import { noReason, reasonProblems, type ReasonValue } from '../../../../work/reasons'
import { useWorkJob } from '../../../../work/useWorkJob'

export default function JobScreen() {
  return <SignedInOnly><JobDetail /></SignedInOnly>
}

/** Which price the next "Send a price" makes, by the booking's step. */
const priceLabel: Partial<Record<string, string>> = { Inspection: 'AfterInspection', Arrived: 'Initial', InProgress: 'ExtraWork' }
const finished = ['Completed', 'Cancelled', 'Refunded']

/**
 * P-11 / P-13 one job: when and where (street and phone only once accepted — D-026, D-017), the customer's words and
 * photos, money, and the answer (accept or turn down). Then the next step, prices on the booking, history, and
 * cancel / report / support. Refreshes every 20 seconds while the job is active.
 */
function JobDetail() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  useWatchBooking(bookingId) // live changes (step 8.4)
  const me = useMe()
  const online = useOnline()
  const now = useNow()
  const queryClient = useQueryClient()
  const [panel, setPanel] = useState<'accept' | 'reject' | null>(null)
  const [done, setDone] = useState<JobFlash | null>(null)
  const [reason, setReason] = useState<ReasonValue>(noReason)
  const [reasonErrors, setReasonErrors] = useState<{ code?: string; note?: string }>({})
  const acceptKey = useRef(newIdempotencyKey())
  const rejectKey = useRef(newIdempotencyKey())
  useFocusEffect(useCallback(() => {
    const next = flash.take<JobFlash>(jobFlashKey(bookingId))
    if (next) setDone(next)
  }, [bookingId]))

  const job = useWorkJob(bookingId, lang, online)
  const active = job.data && !finished.includes(job.data.status)
  const prices = useQuery({ queryKey: jobQuotesKey(bookingId), queryFn: () => quotesApi.bookingQuotes(bookingId), enabled: job.isSuccess,
    refetchInterval: active && online ? 20_000 : false })
  const history = useQuery({ queryKey: [...jobKey(bookingId), 'timeline', lang, job.data?.status], queryFn: () => bookingsApi.timeline(bookingId), enabled: job.isSuccess })
  // A "starting from" job needs its on-site price approved before work starts; the job doesn't say its price basis.
  const onSite = job.data?.status === 'Arrived' && job.data.bookingType === 'FixedPrice'
  const service = useQuery({ queryKey: ['service', job.data?.service.publicId, lang], queryFn: () => catalogApi.service(job.data!.service.publicId), enabled: onSite })
  const refresh = async () => {
    await queryClient.invalidateQueries({ queryKey: jobKey(bookingId) })
    void queryClient.invalidateQueries({ queryKey: jobQuotesKey(bookingId) })
    void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
  }
  const onError = (error: unknown) => {
    setPanel(null)
    if (isConflict(error)) void refresh()
  }
  const accept = useMutation({
    meta: { blocking: 'mobile.busy.updatingJob' },
    mutationFn: () => workApi.accept(bookingId, acceptKey.current),
    onSuccess: async () => { setPanel(null); setDone({ note: 'accepted' }); await refresh() },
    onError: (error) => { acceptKey.current = newIdempotencyKey(); onError(error) },
  })
  const reject = useMutation({
    meta: { blocking: 'mobile.busy.updatingJob' },
    mutationFn: () => workApi.reject(bookingId, { reasonCode: reason.code, note: reason.note.trim() || null }, rejectKey.current),
    onSuccess: async () => { setPanel(null); setDone({ note: 'rejected' }); await refresh() },
    onError: (error) => {
      rejectKey.current = newIdempotencyKey()
      if (error instanceof ApiError && error.fieldErrors.note) setReasonErrors({ note: t('errors.field.REQUIRED') })
      else onError(error)
    },
  })

  if (job.isPending) return <Screen back><LoadingState /></Screen>
  if (job.isError) return <Screen back><ErrorState error={job.error} onRetry={() => void job.refetch()} /></Screen>
  const b = job.data
  const can = (action: string) => b.allowedActions.includes(action)
  const role = me.data?.activeRole
  const answering = role === 'IndividualWorker' || role === 'CompanyAdmin'
  const when = `${formatDayTime(b.slotStartUtc, lang)} – ${formatTime(b.slotEndUtc, lang)}`
  const total = b.priceSummary.currentTotal ?? b.priceSummary.baseAmount
  const dueOver = b.status === 'Requested' && b.responseDueAtUtc !== null && Date.parse(b.responseDueAtUtc) < now
  const startingFrom = onSite && service.data?.priceBasis === 'StartingFrom'
  const onSiteThread = prices.data?.items.find((q) => q.purpose === 'OnSite')
  const extraWorkPending = prices.data?.items.some((q) => q.purpose === 'ExtraWork' && isPending(q.latest)) ?? false
  const canPrice = answering && !extraWorkPending && ((can('submit-quote') && priceLabel[b.status] !== undefined) || (startingFrom && !onSiteThread))
  const afterStep = async (what: string) => {
    if (what !== 'refresh') setDone({ note: what })
    await refresh()
  }
  const sendRejected = () => {
    const found = reasonProblems(reason, false, t('errors.field.REQUIRED'))
    setReasonErrors(found)
    if (!found.code && !found.note) reject.mutate()
  }
  const note = done?.note

  return (
    <Screen back onRefresh={() => void refresh()} refreshing={job.isRefetching}>
      <View style={{ gap: space[2] }}>
        <AppText variant="h1">{b.service.name}</AppText>
        <View style={styles.header}>
          <JobStatusChip status={b.status} />
          <AppText variant="small" tone="muted">{b.bookingNumber} · {t(`bookingType.${b.bookingType}`)}</AppText>
        </View>
        {b.status === 'Requested' && b.responseDueAtUtc && !dueOver && (
          <AppText variant="small" tone="warning">{t('work.answerBy', { time: formatDayTime(b.responseDueAtUtc, lang) })}</AppText>
        )}
      </View>

      {done?.sent !== undefined && <Banner tone="success">{t('jobs.priceSent', { n: localDigits(done.sent, lang) })}</Banner>}
      {note === 'accepted' && <Banner tone="success">{t(role === 'CompanyAdmin' ? 'jobs.accepted.company' : 'jobs.accepted.self')}</Banner>}
      {note === 'rejected' && <Banner tone="info">{t('jobs.rejected')}</Banner>}
      {note === 'withdrawn' && <Banner tone="info">{t('jobs.withdrawn')}</Banner>}
      {note && !['accepted', 'rejected', 'withdrawn'].includes(note) && (
        <Banner tone={['cancelled', 'reported', 'changed'].includes(note) ? 'info' : 'success'}>{t(`jobs.done.${note}`, { number: done?.caseNumber ?? '' })}</Banner>
      )}
      {(accept.isError || reject.isError) && <Banner tone="danger">{jobErrorText(t, accept.error ?? reject.error)}</Banner>}
      {dueOver && <Banner tone="warning">{t('jobs.answerTimeOver')}</Banner>}

      <NextJobStep job={b} online={online} onDone={afterStep}
        context={{ needsOnSitePrice: startingFrom && onSiteThread?.latest.status !== 'Approved', extraWorkPending, member: role === 'CompanyMember' }} />

      {answering && (b.openExtraWorkFlags ?? []).length > 0 && (
        <Section title={t('jobs.flags.title')}>
          {(b.openExtraWorkFlags ?? []).map((f) => (
            <View key={f.flagId} style={{ gap: 2 }}>
              <AppText>{f.note}</AppText>
              <AppText variant="small" tone="muted">{t('jobs.flags.by', { name: f.flaggedBy ?? t('jobs.flags.member'), time: formatDayTime(f.createdAtUtc, lang) })}</AppText>
            </View>
          ))}
          {canPrice && <Button label={t('jobs.flags.price')} onPress={() => router.push(`/work/job/${bookingId}/price`)} />}
        </Section>
      )}

      {(can('accept') || can('reject')) && panel === null && (
        <View style={{ gap: space[3] }}>
          {can('accept') && <Button label={t(`jobs.accept.${b.bookingType}`)} disabled={!online} onPress={() => setPanel('accept')} testID="accept" />}
          {can('reject') && (
            <Button variant="secondary" label={t('jobs.reject')} disabled={!online} testID="reject"
              onPress={() => { setReason(noReason); setReasonErrors({}); setPanel('reject') }} />
          )}
        </View>
      )}
      {panel === 'accept' && (
        <ConfirmBox busy={accept.isPending} confirmLabel={t(`jobs.accept.${b.bookingType}`)}
          message={t(`jobs.acceptSure.${b.bookingType}`, { when, money: total === null ? '' : formatMoney(total, lang) })}
          onConfirm={() => accept.mutate()} onCancel={() => setPanel(null)} />
      )}
      {panel === 'reject' && (
        <Section title={t('jobs.reject')}>
          <AppText tone="muted">{t('jobs.rejectIntro')}</AppText>
          <ReasonPicker list="reason" codes={rejectReasons} value={reason} onChange={setReason} errors={reasonErrors} />
          <Button label={t('jobs.rejectSend')} busy={reject.isPending} onPress={sendRejected} testID="reject-send" />
          <Button variant="secondary" label={t('common.back')} disabled={reject.isPending} onPress={() => setPanel(null)} />
        </Section>
      )}

      <Section title={t('jobs.whenWhere')}>
        <Fact label={t('jobs.when')} value={when} />
        <Fact label={t('jobs.where')} value={b.address.text ?? t('work.area', { municipality: b.address.municipality, ward: b.address.wardNo })} />
        {!b.address.text && b.status === 'Requested' && <AppText variant="small" tone="muted">{t('jobs.addressLater')}</AppText>}
        {b.address.latitude != null && b.address.longitude != null && (
          <Button variant="secondary" label={t('maps.openInMaps')} testID="open-in-maps"
            onPress={() => void openInMaps({ latitude: b.address.latitude!, longitude: b.address.longitude! })} />
        )}
        {b.customer.firstName && <Fact label={t('jobs.customer')} value={b.customer.phone ? b.customer.firstName : `${b.customer.firstName} · ${t('jobs.phoneVerified')}`} />}
        {b.customer.phone && (
          <Button variant="secondary" label={`${t('detail.call', { name: b.customer.firstName ?? '' })} · ${b.customer.phone}`}
            onPress={() => void Linking.openURL(`tel:${b.customer.phone}`)} testID="call-customer" />
        )}
        {b.quantity !== null && <Fact label={t('detail.quantity')} value={formatNumber(b.quantity, lang)} />}
        {b.description && <Fact label={t('confirm.problem')} value={b.description} />}
        {b.photos.length > 0 && <BookingPhotos fileIds={b.photos.map((p) => p.fileId)} label={t('photos.summary')} />}
      </Section>

      <MoneyCard job={b} />

      {role === 'CompanyAdmin' && (
        <Section title={t('detail.member')}>
          <AppText>{b.member ? b.member.firstName : t('detail.notAssigned')}</AppText>
          {!b.member && b.assignDueAtUtc && !finished.includes(b.status) && (
            <AppText variant="small" tone={b.assignmentOverdue ? 'warning' : 'muted'}>{t('jobs.assignBy', { time: formatDayTime(b.assignDueAtUtc, lang) })}</AppText>
          )}
          {can('reassign') && <Button variant="link" label={t('company.assign.titleChange')} onPress={() => router.push(`/work/job/${bookingId}/assign`)} testID="reassign" />}
        </Section>
      )}

      {b.cancellation && (
        <Banner tone="info">
          {`${t('jobs.cancelledOn', { when: formatDayTime(b.cancellation.cancelledAtUtc, lang) })}${b.cancellation.reasonLabel ? ` ${b.cancellation.reasonLabel}.` : ''}`}
        </Banner>
      )}

      {prices.data && prices.data.items.length > 0 && (
        <Section title={t('jobs.prices')}>
          {prices.data.items.map((thread) => (
            <PriceThread key={thread.quoteId} job={b} thread={thread} answering={answering && online}
              onWithdrawn={async () => { setDone({ note: 'withdrawn' }); await refresh() }} />
          ))}
        </Section>
      )}

      {canPrice && (
        <Button variant={b.status === 'InProgress' ? 'secondary' : 'primary'} label={t(`jobs.sendPrice.${priceLabel[b.status] ?? 'Initial'}`)}
          onPress={() => router.push(`/work/job/${bookingId}/price`)} testID="send-price" />
      )}
      {!online && b.allowedActions.length > 0 && <AppText variant="small" tone="muted">{t('jobs.needsInternet')}</AppText>}

      {history.data && history.data.items.length > 0 && (
        <Section title={t('detail.timeline')}>
          <Timeline items={history.data.items} viewer="provider" />
        </Section>
      )}

      {b.status !== 'Requested' && (
        <Button variant="secondary" label={t('chat.open')} onPress={() => router.push(`/work/job/${bookingId}/chat`)} testID="open-chat" />
      )}

      <View style={{ gap: space[1] }}>
        {can('cancel') && <Button variant="link" label={t('jobs.cancel.link')} onPress={() => router.push(`/work/job/${bookingId}/cancel`)} testID="cancel-job" />}
        {can('report-problem') && <Button variant="link" label={t('jobs.report.link')} onPress={() => router.push(`/work/job/${bookingId}/report`)} testID="report-problem" />}
        <Button variant="link" label={t('jobs.contactSupport')} onPress={() => router.push('/cases/new')} />
      </View>
    </Screen>
  )
}

/** Money as the provider sees it: price, visit fee, platform fee and roughly what they keep (D-014). */
function MoneyCard({ job }: { job: ProviderJobDetail }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const p = job.priceSummary
  const money = (n: number) => formatMoney(n, lang)
  const total = p.currentTotal ?? p.baseAmount
  if (total === null && p.visitFee === null) return null
  return (
    <Section title={t('jobs.money')}>
      {p.baseAmount !== null && p.currentTotal !== null && p.currentTotal !== p.baseAmount && <Fact label={t('jobs.basePrice')} value={money(p.baseAmount)} />}
      {total !== null && <Fact label={t('jobs.total')} value={money(total)} />}
      {p.visitFee !== null && <Fact label={t('jobs.visitFee')} value={money(p.visitFee)} />}
      {p.commissionPercent !== null && <Fact label={t('jobs.platformFee')} value={`${localDigits(p.commissionPercent, lang)}%`} />}
      {p.estimatedNet !== null && (
        <View style={styles.net} testID="you-get">
          <AppText variant="bodyStrong">{t('jobs.youGet')}</AppText>
          <AppText variant="bodyStrong" style={{ color: color.success }}>{money(p.estimatedNet)}</AppText>
        </View>
      )}
      <AppText variant="small" tone="muted">{t(`jobs.payment.${job.paymentMethod}`)}</AppText>
      {(job.payments ?? []).map((item) => (
        <View key={item.purpose} style={styles.payment} testID={`payment-${item.purpose}`}>
          <View style={styles.payRow}>
            <PaymentChip status={item.status} />
            <AppText style={{ flex: 1 }}>{t(`payPurpose.${item.purpose}`)}: <AppText variant="bodyStrong">{money(item.amountDue)}</AppText></AppText>
          </View>
          {item.cashRecordedAmount !== null && <AppText variant="small" tone="muted">{t('cash.youRecorded', { money: money(item.cashRecordedAmount) })}</AppText>}
          {item.status === 'CashMismatch' && item.customerConfirmedAmount !== null && (
            <Banner tone="info">{t('cash.mismatch', { money: money(item.customerConfirmedAmount) })}</Banner>
          )}
          {item.method === 'Cash' && item.status === 'Pending' && item.cashRecordedAmount !== null && (
            <AppText variant="small" tone="muted">{t('cash.awaitingCustomer')}</AppText>
          )}
          {item.canRecordCash && (
            <Button label={t(item.purpose === 'CancellationFee' ? 'cash.recordFee' : 'cash.record')} testID="record-cash"
              onPress={() => router.push({ pathname: '/work/job/[bookingId]/cash', params: { bookingId: job.publicId, purpose: item.purpose } })} />
          )}
        </View>
      ))}
    </Section>
  )
}

/** One price on the booking: its latest version, earlier versions, and what the provider can do with it now. */
function PriceThread({ job, thread, answering, onWithdrawn }: {
  job: ProviderJobDetail
  thread: BookingQuoteThread
  answering: boolean
  onWithdrawn: () => Promise<void>
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [withdrawing, setWithdrawing] = useState(false)
  const [showHistory, setShowHistory] = useState(false)
  const [reason, setReason] = useState<ReasonValue>(noReason)
  const [errors, setErrors] = useState<{ code?: string; note?: string }>({})
  const key = useRef(newIdempotencyKey())
  const latest = thread.latest
  // Taking back the on-site price ends the booking, so it needs a cancel reason (server BookingQuoteService).
  const cancels = thread.purpose === 'OnSite'
  const withdraw = useMutation({
    mutationFn: () => workApi.withdrawQuote(thread.quoteId, latest.versionNo,
      { reasonCode: cancels ? reason.code : null, note: reason.note.trim() || null }, key.current),
    onSuccess: async () => { setWithdrawing(false); await onWithdrawn() },
    onError: () => { key.current = newIdempotencyKey() },
  })
  const pending = isPending(latest)
  const canChange = answering && (pending || (latest.status === 'Approved' && isMainPrice(thread.purpose) && job.status === 'QuotationApproved'))
  const confirmWithdraw = () => {
    const found = cancels ? reasonProblems(reason, false, t('errors.field.REQUIRED')) : {}
    setErrors(found)
    if (!found.code && !found.note) withdraw.mutate()
  }
  return (
    <View style={styles.thread} testID={`price-${thread.purpose}`}>
      <View style={styles.header}>
        <AppText variant="bodyStrong">{t(`quotePurpose.${thread.purpose}`)} · {t('quote.version', { n: localDigits(latest.versionNo, lang) })}</AppText>
        <QuoteChip version={latest} />
      </View>
      <QuoteView version={latest} previous={thread.versions.find((v) => v.versionNo === latest.versionNo - 1)} />
      {thread.versions.length > 1 && (
        <>
          <Button variant="link" label={t('quote.history')} onPress={() => setShowHistory(!showHistory)} />
          {showHistory && <VersionHistory versions={thread.versions} viewer="provider" />}
        </>
      )}
      {withdraw.isError && <Banner tone="danger">{jobErrorText(t, withdraw.error)}</Banner>}
      {withdrawing ? (
        <View style={{ gap: space[3] }}>
          <AppText>{t(cancels ? 'jobs.withdrawCancels' : 'jobs.withdrawSure')}</AppText>
          {cancels && <ReasonPicker list="cancelReason" codes={cancelReasons} value={reason} onChange={setReason} errors={errors} testID="withdraw-reason" />}
          <Button variant="danger" label={t('jobs.withdraw')} busy={withdraw.isPending} onPress={confirmWithdraw} testID="withdraw-confirm" />
          <Button variant="secondary" label={t('common.back')} disabled={withdraw.isPending} onPress={() => setWithdrawing(false)} />
        </View>
      ) : (
        <>
          {canChange && <Button variant="secondary" label={t('jobs.changePrice')} testID="change-price"
            onPress={() => router.push({ pathname: '/work/job/[bookingId]/price', params: { bookingId: job.publicId, quote: thread.quoteId } })} />}
          {answering && pending && <Button variant="secondary" label={t('jobs.withdraw')} onPress={() => setWithdrawing(true)} testID="withdraw" />}
        </>
      )}
    </View>
  )
}

const styles = StyleSheet.create({
  payment: { gap: space[2], marginTop: space[2], paddingTop: space[3], borderTopWidth: 1, borderTopColor: color.border },
  payRow: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  header: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', gap: space[2] },
  thread: { gap: space[3], paddingTop: space[3], borderTopWidth: 1, borderTopColor: color.border },
  net: { flexDirection: 'row', justifyContent: 'space-between', paddingTop: space[2], borderTopWidth: 1, borderTopColor: color.border },
})
