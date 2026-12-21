import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Redirect, router, useFocusEffect } from 'expo-router'
import { useCallback, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { accountApi } from '../../api/account'
import { bookingsApi, type PaymentMethod, type PricePreview } from '../../api/bookings'
import { catalogApi } from '../../api/catalog'
import { ApiError, newIdempotencyKey } from '../../api/client'
import { addressesKey } from '../../api/queryKeys'
import { useSession } from '../../api/session'
import { meKey } from '../../auth/useMe'
import { bookingDraft, newAddress, signInReturn, type BookingDraft } from '../../booking/draft'
import { qtyText } from '../../catalog/price'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { ChoiceList } from '../../components/Choice'
import { ConfirmBox } from '../../components/ConfirmBox'
import { PhotoPicker } from '../../components/PhotoPicker'
import { Screen } from '../../components/Screen'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { localDigits } from '../../i18n'
import { errorText } from '../../lib/errorText'
import { formatDayTime, formatMoney } from '../../lib/format'
import { photosReady, type PickedPhoto } from '../../lib/photos'
import { useOnline } from '../../lib/useOnline'
import { color, space } from '../../theme'

type ReadyDraft = BookingDraft & { providerId: string; description: string }

/**
 * C-08 Review and send (step 3 of 3, signed in): provider, address, job, the server's price preview, cancellation
 * terms and payment method, then the booking request is sent once (idempotency key). Nothing is paid now.
 */
export default function ConfirmScreen() {
  const { t } = useTranslation()
  const status = useSession().status
  const draft = bookingDraft.get()
  if (status === 'unknown') return <Screen back><LoadingState /></Screen>
  if (status === 'signedOut') {
    signInReturn.set('/book/confirm')
    return <Redirect href="/sign-in" />
  }
  if (!draft?.providerId || !draft.description) {
    return (
      <Screen back>
        <EmptyState message={t('confirm.startAgain')} action={{ label: t('nav.home'), onPress: () => router.replace('/') }} />
      </Screen>
    )
  }
  return <ConfirmForm draft={draft as ReadyDraft} />
}

function ConfirmForm({ draft }: { draft: ReadyDraft }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const queryClient = useQueryClient()
  const [addressId, setAddressId] = useState<string | undefined>(draft.addressId)
  const [payment, setPayment] = useState<PaymentMethod | undefined>()
  const [confirming, setConfirming] = useState(false)
  const [problem, setProblem] = useState<{ text: string; retry?: boolean } | null>(null)
  const idempotencyKey = useRef(newIdempotencyKey())
  const [photos, setPhotos] = useState<PickedPhoto[]>(() => (draft.photos ?? []).map((p) => ({
    key: p.uploadId, name: p.name, uri: p.uri, type: 'image/jpeg', uploadId: p.uploadId, status: 'done' as const })))
  function changePhotos(next: PickedPhoto[]) {
    setPhotos(next)
    bookingDraft.update({ photos: next.filter((p) => p.uploadId).map((p) => ({ uploadId: p.uploadId!, name: p.name, uri: p.uri })) })
  }

  useFocusEffect(useCallback(() => {
    const added = newAddress.take()
    if (added) { setAddressId(added); bookingDraft.update({ addressId: added }) }
  }, []))

  const service = useQuery({ queryKey: ['service', draft.serviceId, lang], queryFn: () => catalogApi.service(draft.serviceId) })
  const provider = useQuery({ queryKey: ['provider', draft.providerId, lang], queryFn: () => catalogApi.provider(draft.providerId) })
  const addresses = useQuery({ queryKey: addressesKey, queryFn: accountApi.addresses })
  const inWard = addresses.data?.items.filter((a) => a.ward.wardId === draft.wardId && a.ward.isEnabled) ?? []
  const chosen = addresses.data?.items.find((a) => a.addressId === addressId)
  const wrongWard = chosen !== undefined && chosen.ward.wardId !== draft.wardId
  const address = wrongWard ? undefined : chosen ?? (inWard.length === 1 ? inWard[0] : undefined)

  const previewInput = address ? {
    serviceId: draft.serviceId, providerId: draft.providerId, addressId: address.addressId,
    slotStartUtc: draft.slotStartUtc, slotEndUtc: draft.slotEndUtc, quantity: draft.quantity,
  } : null
  const previewKey = ['price-preview', previewInput]
  const preview = useQuery({ queryKey: previewKey, queryFn: () => bookingsApi.preview(previewInput!), enabled: previewInput !== null })
  const name = provider.data?.displayName ?? ''

  const send = useMutation({
    mutationFn: () => bookingsApi.create({
      ...previewInput!, description: draft.description, uploadIds: photos.map((p) => p.uploadId!),
      paymentMethod: payment!, expectedEstimatedTotal: preview.data!.estimatedTotal,
    }, idempotencyKey.current),
    onSuccess: async (booking) => {
      bookingDraft.clear()
      await queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void queryClient.invalidateQueries({ queryKey: meKey })
      router.dismissAll()
      router.replace({ pathname: '/book/sent', params: { number: booking.bookingNumber, name } })
    },
    onError: (error) => {
      setConfirming(false)
      idempotencyKey.current = newIdempotencyKey() // A refused request may be tried again with new details.
      if (!(error instanceof ApiError)) return setProblem({ text: errorText(t, error) })
      switch (error.code) {
        case 'PRICE_CHANGED':
          if (error.details?.preview) queryClient.setQueryData(previewKey, error.details.preview as PricePreview)
          return setProblem({ text: t('confirm.priceChanged') })
        case 'SLOT_TAKEN':
        case 'PROVIDER_UNAVAILABLE':
        case 'COMPANY_NO_AVAILABLE_MEMBER':
          return setProblem({ text: t('confirm.noLongerFree', { name }), retry: true })
        case 'AREA_NOT_SERVED':
          return setProblem({ text: t('confirm.areaNotServed'), retry: true })
        default:
          return setProblem({ text: errorText(t, error) })
      }
    },
  })

  function askToSend() {
    if (!address) return setProblem({ text: t('confirm.chooseAddress') })
    if (!payment) return setProblem({ text: t('confirm.choosePayment') })
    if (!photosReady(photos)) return setProblem({ text: t('photos.waitForUploads') })
    setProblem(null)
    setConfirming(true)
  }

  if (service.isPending || provider.isPending || addresses.isPending) return <Screen back><LoadingState /></Screen>
  const loadError = service.error ?? provider.error ?? addresses.error
  if (loadError) {
    return <Screen back><ErrorState error={loadError} onRetry={() => { void service.refetch(); void provider.refetch(); void addresses.refetch() }} /></Screen>
  }
  const s = service.data!
  const p = preview.data
  const backToResults = () => router.dismissTo('/book/providers')
  const backToWhen = () => router.dismissTo(`/book/${draft.serviceId}`)

  return (
    <Screen back footer={confirming && p ? (
      <ConfirmBox message={t('confirm.sure', { name, money: formatMoney(p.estimatedTotal, lang) })} confirmLabel={t('confirm.send')}
        busy={send.isPending} onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
    ) : (
      <>
        {problem && <Banner tone="danger">{problem.text}</Banner>}
        {problem?.retry && (
          <View style={styles.links}>
            <Button variant="link" label={t('confirm.chooseAnotherProvider')} onPress={backToResults} />
            <Button variant="link" label={t('confirm.pickAnotherTime')} onPress={backToWhen} />
          </View>
        )}
        <Button label={t('confirm.send')} onPress={askToSend} disabled={!online || !p} testID="send-booking" />
        {!online && <AppText variant="small" tone="muted">{t('service.offline')}</AppText>}
      </>
    )}>
      <AppText variant="small" tone="muted">{t('book.step', { n: localDigits(3, lang), total: localDigits(3, lang) })}</AppText>
      <AppText variant="h1">{t('confirm.title')}</AppText>

      <Card style={styles.inline}>
        <AppText style={{ flex: 1 }}><AppText variant="bodyStrong">{name}</AppText> · {t(`providers.${provider.data!.type === 'Company' ? 'company' : 'individual'}`)}</AppText>
        <Button variant="link" label={t('confirm.change')} onPress={backToResults} />
      </Card>

      <Card>
        <AppText variant="h2">{t('confirm.address')}</AppText>
        {wrongWard && <Banner tone="warning">{t('confirm.otherWard')}</Banner>}
        {inWard.length === 0 ? (
          <EmptyState message={t('confirm.noAddressInArea')}
            action={{ label: t('book.addAddress'), onPress: () => router.push('/account/address?from=booking') }} />
        ) : (
          <>
            <ChoiceList hideLabel label={t('confirm.address')} value={address?.addressId} testID="address"
              onChange={(id) => { setAddressId(id); bookingDraft.update({ addressId: id }) }}
              options={inWard.map((a) => ({ value: a.addressId, label: `${a.label} — ${a.streetLandmark}`,
                detail: t('addresses.area', { municipality: a.ward.municipality.name, ward: localDigits(a.ward.wardNo, lang), district: a.ward.district.name }) }))} />
            <Button variant="link" label={t('book.addAddress')} onPress={() => router.push('/account/address?from=booking')} />
          </>
        )}
      </Card>

      <Card>
        <AppText variant="h2">{t('confirm.job')}</AppText>
        <Fact label={t('confirm.service')} value={`${s.name}${draft.quantity ? ` · ${qtyText(t, draft.quantity, s.priceBasis, s.unitName, lang)}` : ''}`} />
        <Fact label={t('confirm.when')} value={formatDayTime(draft.slotStartUtc, lang)} />
        <Fact label={t('confirm.problem')} value={draft.description} />
        <Button variant="link" label={t('common.edit')} onPress={backToWhen} />
        <PhotoPicker label={t('photos.label')} photos={photos} onChange={changePhotos} purpose="BookingPhoto" />
      </Card>

      <Card>
        <AppText variant="h2">{t('confirm.price')}</AppText>
        {!address ? <AppText tone="muted">{t('confirm.priceAfterAddress')}</AppText>
          : preview.isPending ? <LoadingState />
          : preview.isError ? <ErrorState error={preview.error} onRetry={() => void preview.refetch()} />
          : p && (
            <>
              {p.lines.map((line) => (
                <View key={line.label} style={styles.line}>
                  <AppText style={{ flex: 1 }}>{line.label}</AppText>
                  <AppText>{formatMoney(line.amount, lang)}</AppText>
                </View>
              ))}
              <View style={[styles.line, styles.total]}>
                <AppText variant="bodyStrong" style={{ flex: 1 }}>{t('confirm.estimatedTotal')}</AppText>
                <AppText variant="bodyStrong" testID="estimated-total">{formatMoney(p.estimatedTotal, lang)}</AppText>
              </View>
              {p.isStartingPrice && <AppText variant="small">{t('confirm.startingPrice')}</AppText>}
              {p.visitFee !== null && (
                <AppText variant="small">{t('confirm.visitFee', { money: formatMoney(p.visitFee, lang) })}{p.visitFeeDisclosure ? ` ${p.visitFeeDisclosure}` : ''}</AppText>
              )}
              <AppText variant="small" tone="muted">{t('service.payAfter')}</AppText>
            </>
          )}
      </Card>

      {p && (
        <Card>
          <AppText variant="h2">{t('service.cancellation')}</AppText>
          <AppText>{p.cancellation.feeAfter > 0
            ? t('confirm.cancelTerms', { name, money: formatMoney(p.cancellation.feeAfter, lang) })
            : t('confirm.cancelFree', { name })}</AppText>
        </Card>
      )}

      <Card>
        <ChoiceList label={t('confirm.payment')} value={payment} onChange={(v) => setPayment(v as PaymentMethod)} testID="payment"
          options={[{ value: 'Cash', label: t('confirm.cash') }, { value: 'Online', label: t('confirm.online') }]} />
        <AppText variant="small" tone="muted">{t('confirm.paymentHelper')}</AppText>
      </Card>

      {p && <AppText>{t('confirm.respondBy', { name, when: formatDayTime(p.providerResponseDueAtUtc, lang) })}</AppText>}
    </Screen>
  )
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <View style={{ gap: 2 }}>
      <AppText variant="small" tone="muted">{label}</AppText>
      <AppText>{value}</AppText>
    </View>
  )
}

const styles = StyleSheet.create({
  inline: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  links: { flexDirection: 'row', flexWrap: 'wrap', gap: space[4] },
  line: { flexDirection: 'row', gap: space[3] },
  total: { borderTopWidth: 1, borderTopColor: color.border, paddingTop: space[2] },
})
