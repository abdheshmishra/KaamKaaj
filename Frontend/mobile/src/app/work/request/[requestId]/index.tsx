import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useFocusEffect, useLocalSearchParams } from 'expo-router'
import { useCallback, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { ApiError, newIdempotencyKey } from '../../../../api/client'
import { rejectReasons, workApi, type ProviderJobRequest } from '../../../../api/work'
import { AppText } from '../../../../components/AppText'
import { Banner } from '../../../../components/Banner'
import { BookingPhotos, StatusChip } from '../../../../components/BookingParts'
import { Button } from '../../../../components/Button'
import { ConfirmBox } from '../../../../components/ConfirmBox'
import { Fact, Section } from '../../../../components/Section'
import { Screen } from '../../../../components/Screen'
import { SignedInOnly } from '../../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../../components/States'
import { TextField } from '../../../../components/TextField'
import { localDigits } from '../../../../i18n'
import { flash, workRequestFlashKey, type JobFlash } from '../../../../lib/flash'
import { addDays, formatDay, formatDayTime, formatMoney, formatTime, nepalDateOf, nepalToday } from '../../../../lib/format'
import { useOnline } from '../../../../lib/useOnline'
import { OfferChip, QuoteChip, QuoteView } from '../../../../quotes/quoteParts'
import { space } from '../../../../theme'
import { ReasonPicker } from '../../../../work/jobParts'
import { isConflict, jobErrorText } from '../../../../work/jobErrorText'
import { VisitTimeFields } from '../../../../work/QuoteForm'
import { maxValidDays, nepalMomentUtc, visitProblems, type VisitTime } from '../../../../work/quoteDraft'
import { requestKey } from '../../../../work/queryKeys'
import { noReason, type ReasonValue } from '../../../../work/reasons'

export default function RequestScreen() {
  return <SignedInOnly><RequestDetail /></SignedInOnly>
}

const isOpen = (r: ProviderJobRequest) => r.status === 'Open' || r.status === 'QuotesReceived'

/**
 * P-11 for a quote request: what the customer needs (area only — never the street or phone), then the provider's one
 * answer: a quote (P-12), an inspection offer, or "not interested". After answering it shows that answer.
 */
function RequestDetail() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { requestId } = useLocalSearchParams<{ requestId: string }>()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [sent, setSent] = useState<number | undefined>()
  const [panel, setPanel] = useState<'inspect' | 'decline' | 'withdraw' | null>(null)
  const [done, setDone] = useState<'offered' | 'declined' | 'withdrawn' | null>(null)
  useFocusEffect(useCallback(() => {
    const next = flash.take<JobFlash>(workRequestFlashKey(requestId))
    if (next?.sent !== undefined) setSent(next.sent)
  }, [requestId]))

  const request = useQuery({ queryKey: [...requestKey(requestId), lang], queryFn: () => workApi.request(requestId) })
  const after = (what: typeof done) => async () => {
    setPanel(null)
    setDone(what)
    await queryClient.invalidateQueries({ queryKey: requestKey(requestId) })
    void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
  }
  const withdrawKey = useRef(newIdempotencyKey())
  const withdraw = useMutation({
    mutationFn: (offerId: string) => workApi.withdrawOffer(requestId, offerId, withdrawKey.current),
    onSuccess: after('withdrawn'),
    onError: (error) => { withdrawKey.current = newIdempotencyKey(); if (isConflict(error)) void request.refetch() },
  })

  if (request.isPending) return <Screen back><LoadingState /></Screen>
  if (request.isError) return <Screen back><ErrorState error={request.error} onRetry={() => void request.refetch()} /></Screen>
  const r = request.data
  const money = (n: number) => formatMoney(n, lang)
  const can = (action: string) => r.allowedActions.includes(action)
  const mine = r.myResponse
  const budget = r.budgetMin !== null && r.budgetMax !== null
    ? t('jobs.request.budgetRange', { min: money(r.budgetMin), max: money(r.budgetMax) })
    : r.budgetMax !== null ? t('request.budgetUpTo', { money: money(r.budgetMax) }) : null

  return (
    <Screen back onRefresh={() => void request.refetch()} refreshing={request.isRefetching}>
      <View style={{ gap: space[2] }}>
        <AppText variant="h1">{r.service.name}</AppText>
        <View style={styles.header}>
          <StatusChip tone={isOpen(r) ? 'warning' : 'neutral'} label={t(`jobs.requestStatus.${r.status}`)} />
          <AppText variant="small" tone="muted">{t('work.quoteRequest')}</AppText>
        </View>
        {isOpen(r) && <AppText variant="small" tone="warning">{t('work.openUntil', { time: formatDayTime(r.expiresAtUtc, lang) })}</AppText>}
      </View>

      {sent !== undefined && <Banner tone="success">{t('jobs.request.quoteSent', { n: localDigits(sent, lang) })}</Banner>}
      {done && <Banner tone={done === 'offered' ? 'success' : 'info'}>{t(`jobs.request.done.${done}`)}</Banner>}
      {withdraw.isError && <Banner tone="danger">{jobErrorText(t, withdraw.error)}</Banner>}
      {!isOpen(r) && mine.response === 'Pending' && <Banner tone="info">{t('jobs.request.closed')}</Banner>}

      <Section title={t('jobs.request.what')}>
        <Fact label={t('jobs.where')} value={t('work.area', { municipality: r.area.municipality, ward: r.area.wardNo })} />
        <AppText variant="small" tone="muted">{t('jobs.addressLater')}</AppText>
        {r.preferredFromUtc && r.preferredToUtc && (
          <Fact label={t('jobs.request.when')} value={`${formatDay(nepalDateOf(r.preferredFromUtc), lang)} – ${formatDay(nepalDateOf(r.preferredToUtc), lang)}${
            r.preferredTimeOfDay !== 'Any' ? ` · ${t(`timeOfDay.${r.preferredTimeOfDay}`)}` : ''}`} />
        )}
        {r.customer.firstName && <Fact label={t('jobs.customer')} value={`${r.customer.firstName} · ${t('jobs.phoneVerified')}`} />}
        {budget && <Fact label={t('request.budget')} value={budget} />}
        <Fact label={t('confirm.problem')} value={r.description} />
        {r.photos.length > 0 && <BookingPhotos fileIds={r.photos.map((p) => p.fileId)} label={t('photos.summary')} />}
      </Section>

      {mine.quote && (
        <Section title={t('jobs.request.yourQuote', { n: localDigits(mine.quote.versionNo, lang) })} testID="my-quote">
          <QuoteChip version={mine.quote} />
          <QuoteView version={mine.quote} />
          {can('revise-quote') && <Button variant="secondary" label={t('jobs.changePrice')} onPress={() => router.push(`/work/request/${requestId}/quote`)} />}
        </Section>
      )}

      {mine.inspectionOffer && (
        <Section title={t('jobs.request.yourOffer')} testID="my-offer">
          <OfferChip status={mine.inspectionOffer.status} />
          <Fact label={t('jobs.inspect.fee')} value={money(mine.inspectionOffer.fee)} />
          <Fact label={t('quote.proposedTime')}
            value={`${formatDayTime(mine.inspectionOffer.proposedSlotStartUtc, lang)} – ${formatTime(mine.inspectionOffer.proposedSlotEndUtc, lang)}`} />
          <Fact label={t('quote.terms')} value={mine.inspectionOffer.termsText} />
          {can('withdraw-offer') && (panel === 'withdraw' ? (
            <ConfirmBox danger message={t('jobs.inspect.withdrawSure')} confirmLabel={t('jobs.inspect.withdraw')} busy={withdraw.isPending}
              onConfirm={() => withdraw.mutate(mine.inspectionOffer!.offerId)} onCancel={() => setPanel(null)} />
          ) : <Button variant="secondary" label={t('jobs.inspect.withdraw')} disabled={!online} onPress={() => setPanel('withdraw')} />)}
        </Section>
      )}

      {mine.response === 'Declined' && <Banner tone="info">{t('jobs.request.declined')}</Banner>}

      {can('submit-quote') && panel === null && (
        <View style={{ gap: space[3] }}>
          <Button label={t('jobs.request.createQuote')} disabled={!online} onPress={() => router.push(`/work/request/${requestId}/quote`)} testID="create-quote" />
          {can('offer-inspection') && <Button variant="secondary" label={t('jobs.inspect.offer')} disabled={!online} onPress={() => setPanel('inspect')} testID="offer-inspection" />}
          {can('decline') && <Button variant="secondary" label={t('jobs.request.notInterested')} disabled={!online} onPress={() => setPanel('decline')} testID="decline" />}
        </View>
      )}
      {!online && can('submit-quote') && <AppText variant="small" tone="muted">{t('jobs.needsInternet')}</AppText>}
      {panel === 'inspect' && r.inspectionFee !== null && (
        <InspectionOfferPanel request={r} onDone={after('offered')} onCancel={() => setPanel(null)} onConflict={() => void request.refetch()} />
      )}
      {panel === 'decline' && <DeclinePanel requestId={requestId} onDone={after('declined')} onCancel={() => setPanel(null)} />}
    </Screen>
  )
}

function InspectionOfferPanel({ request, onDone, onCancel, onConflict }: {
  request: ProviderJobRequest
  onDone: () => Promise<void>
  onCancel: () => void
  onConflict: () => void
}) {
  const { t, i18n } = useTranslation()
  const today = nepalToday()
  const window = {
    min: request.preferredFromUtc && nepalDateOf(request.preferredFromUtc) > today ? nepalDateOf(request.preferredFromUtc) : today,
    max: request.preferredToUtc ? nepalDateOf(request.preferredToUtc) : addDays(today, maxValidDays),
  }
  const [terms, setTerms] = useState('')
  const [visit, setVisit] = useState<VisitTime>({ day: '', start: '10:00', end: '11:00' })
  const [problems, setProblems] = useState<{ terms?: string; day?: string; end?: string }>({})
  const [confirming, setConfirming] = useState(false)
  const sendKey = useRef(newIdempotencyKey())
  const send = useMutation({
    meta: { blocking: 'mobile.busy.sendingQuote' },
    mutationFn: () => workApi.offerInspection(request.publicId, {
      termsText: terms.trim(), proposedSlotStartUtc: nepalMomentUtc(visit.day, visit.start), proposedSlotEndUtc: nepalMomentUtc(visit.day, visit.end),
    }, sendKey.current),
    onSuccess: onDone,
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) sendKey.current = newIdempotencyKey()
      if (isConflict(error)) onConflict()
    },
  })
  const check = () => {
    const found = { ...visitProblems(visit, t, window), ...(terms.trim() ? {} : { terms: t('errors.field.REQUIRED') }) }
    setProblems(found)
    if (Object.keys(found).length === 0) setConfirming(true)
  }
  return (
    <Section title={t('jobs.inspect.offer')} testID="inspect-panel">
      <AppText>{t('jobs.inspect.intro', { money: formatMoney(request.inspectionFee ?? 0, i18n.language) })}</AppText>
      {send.isError && <Banner tone="danger">{jobErrorText(t, send.error)}</Banner>}
      <TextField label={t('jobs.inspect.terms')} helper={t('jobs.inspect.termsHelper')} multiline maxLength={1000} value={terms}
        error={problems.terms} onChangeText={setTerms} testID="inspect-terms" />
      <VisitTimeFields value={visit} onChange={setVisit} min={window.min} max={window.max} errors={problems} />
      {confirming ? (
        <ConfirmBox message={t('jobs.inspect.sendSure')} confirmLabel={t('jobs.inspect.send')} busy={send.isPending}
          onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <>
          <Button label={t('jobs.inspect.send')} onPress={check} testID="inspect-send" />
          <Button variant="secondary" label={t('common.back')} onPress={onCancel} />
        </>
      )}
    </Section>
  )
}

function DeclinePanel({ requestId, onDone, onCancel }: { requestId: string; onDone: () => Promise<void>; onCancel: () => void }) {
  const { t } = useTranslation()
  const [reason, setReason] = useState<ReasonValue>(noReason)
  const sendKey = useRef(newIdempotencyKey())
  const send = useMutation({
    mutationFn: () => workApi.decline(requestId, { reasonCode: reason.code || null, note: reason.note.trim() || null }, sendKey.current),
    onSuccess: onDone,
    onError: () => { sendKey.current = newIdempotencyKey() },
  })
  return (
    <Section title={t('jobs.request.notInterested')} testID="decline-panel">
      <AppText tone="muted">{t('jobs.request.declineIntro')}</AppText>
      {send.isError && <Banner tone="danger">{jobErrorText(t, send.error)}</Banner>}
      <ReasonPicker list="reason" codes={rejectReasons} value={reason} onChange={setReason} optional errors={{}} />
      <Button label={t('jobs.request.declineSend')} busy={send.isPending} onPress={() => send.mutate()} testID="decline-send" />
      <Button variant="secondary" label={t('common.back')} disabled={send.isPending} onPress={onCancel} />
    </Section>
  )
}

const styles = StyleSheet.create({
  header: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', gap: space[2] },
})
