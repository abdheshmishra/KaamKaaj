import { useQuery } from '@tanstack/react-query'
import { router, useFocusEffect, useLocalSearchParams } from 'expo-router'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { accountApi } from '../../api/account'
import { catalogApi, type ServiceDetail, type Slot } from '../../api/catalog'
import { addressesKey } from '../../api/queryKeys'
import { useSession } from '../../api/session'
import { bookingDraft, newAddress } from '../../booking/draft'
import { needsQuantity } from '../../catalog/price'
import { AppText } from '../../components/AppText'
import { AreaPicker, type AreaPath } from '../../components/AreaPicker'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { ChoiceList, Chips } from '../../components/Choice'
import { PhotoPicker } from '../../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../../lib/photos'
import { Screen } from '../../components/Screen'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { TextField } from '../../components/TextField'
import { localDigits, westernDigits } from '../../i18n'
import { addDays, formatDay, formatTime, nepalToday } from '../../lib/format'
import { useNow } from '../../lib/useNow'
import { useOnline } from '../../lib/useOnline'
import { space } from '../../theme'

const days = 14

/**
 * C-05 Where and when (step 1 of 3): a saved address (or an area for visitors), a day in the next 14 days and a time
 * that shows whether any provider is free, how many units or hours, the problem and photos (photos need sign-in).
 */
export default function WhereWhenScreen() {
  const { i18n } = useTranslation()
  const { serviceId } = useLocalSearchParams<{ serviceId: string }>()
  const service = useQuery({ queryKey: ['service', serviceId, i18n.language], queryFn: () => catalogApi.service(serviceId) })
  if (service.isPending) return <Screen back><LoadingState /></Screen>
  if (service.isError) return <Screen back><ErrorState error={service.error} onRetry={() => void service.refetch()} /></Screen>
  return <WhereWhenForm service={service.data} />
}

function WhereWhenForm({ service }: { service: ServiceDetail }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const now = useNow(30_000)
  const signedIn = useSession().status === 'signedIn'
  const draft = bookingDraft.get(service.serviceId)
  const today = nepalToday(now)

  const [addressId, setAddressId] = useState<string | undefined>(draft?.addressId)
  const [area, setArea] = useState<AreaPath>({ wardId: draft && !draft.addressId ? draft.wardId : undefined })
  const [date, setDate] = useState(draft?.date && draft.date >= today ? draft.date : today)
  const [slot, setSlot] = useState<Slot | null>(() => draft?.slotStartUtc && draft.date >= today
    ? { slotStartUtc: draft.slotStartUtc, slotEndUtc: draft.slotEndUtc, localStart: '', hasAvailableProvider: true } : null)
  const minQuantity = service.priceBasis === 'PerHour' ? Math.ceil(service.minHours ?? 1) : 1
  const [quantityText, setQuantityText] = useState(String(draft?.quantity ?? minQuantity))
  const [description, setDescription] = useState(draft?.description ?? '')
  const [photos, setPhotos] = useState<PickedPhoto[]>(() => (draft?.photos ?? []).map((p) => ({
    key: p.uploadId, name: p.name, uri: p.uri, type: 'image/jpeg', uploadId: p.uploadId, status: 'done' as const })))
  const [problem, setProblem] = useState<string | null>(null)

  // Coming back from "Add an address": select the new one.
  useFocusEffect(useCallback(() => {
    const added = newAddress.take()
    if (added) { setAddressId(added); setSlot(null) }
  }, []))

  const addresses = useQuery({ queryKey: addressesKey, queryFn: accountApi.addresses, enabled: signedIn })
  const usable = addresses.data?.items.filter((a) => a.ward.isEnabled) ?? []
  const chosenAddress = addresses.data?.items.find((a) => a.addressId === addressId)
    ?? (addressId === undefined ? usable.find((a) => a.isDefault) ?? (usable.length === 1 ? usable[0] : undefined) : undefined)
  const wardId = signedIn ? chosenAddress?.ward.wardId : area.wardId

  const quantity = needsQuantity(service.priceBasis) ? Number(westernDigits(quantityText)) : undefined
  const quantityValid = quantity === undefined
    || (Number.isInteger(quantity) && quantity >= minQuantity && quantity <= service.maxQuantity)

  const slots = useQuery({
    queryKey: ['slots', service.serviceId, wardId, date, quantityValid ? quantity : null],
    queryFn: () => catalogApi.slots(service.serviceId, wardId!, date, quantityValid ? quantity : undefined),
    enabled: wardId !== undefined,
  })
  const open = slots.data?.slots.filter((s) => Date.parse(s.slotStartUtc) > now) ?? []

  function submit() {
    const missing = !wardId ? t('book.chooseWhere') : !quantityValid ? t('book.quantityInvalid', {
      min: localDigits(minQuantity, lang), max: localDigits(service.maxQuantity, lang) })
      : !slot ? t('book.chooseSlot') : !description.trim() ? t('book.describeRequired')
        : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (missing || !wardId || !slot) return
    bookingDraft.set({
      serviceId: service.serviceId, wardId, addressId: signedIn ? chosenAddress?.addressId : undefined, date,
      slotStartUtc: slot.slotStartUtc, slotEndUtc: slot.slotEndUtc, quantity, description: description.trim(),
      photos: photos.map((p) => ({ uploadId: p.uploadId!, name: p.name, uri: p.uri })),
      providerId: draft?.providerId,
    })
    router.push('/book/providers')
  }

  const areaText = (a: NonNullable<typeof chosenAddress>) => t('addresses.area', {
    municipality: a.ward.municipality.name, ward: localDigits(a.ward.wardNo, lang), district: a.ward.district.name })

  return (
    <Screen back footer={
      <>
        {problem && <Banner tone="danger">{problem}</Banner>}
        <Button label={t('book.seeProviders')} disabled={!online} onPress={submit} testID="see-providers" />
      </>
    }>
      <AppText variant="small" tone="muted">{t('book.step', { n: localDigits(1, lang), total: localDigits(3, lang) })}</AppText>
      <AppText variant="h1">{t('book.title', { service: service.name })}</AppText>

      <Card>
        <AppText variant="h2">{t('book.where')}</AppText>
        {signedIn ? (
          addresses.isPending ? <LoadingState /> : addresses.isError
            ? <ErrorState error={addresses.error} onRetry={() => void addresses.refetch()} />
            : addresses.data.items.length === 0
              ? <EmptyState message={t('book.noAddresses')}
                  action={{ label: t('addresses.add'), onPress: () => router.push('/account/address?from=booking') }} />
              : (
                <>
                  <ChoiceList hideLabel label={t('book.where')} testID="address" value={chosenAddress?.addressId}
                    onChange={(id) => { setAddressId(id); setSlot(null) }}
                    options={addresses.data.items.map((a) => ({
                      value: a.addressId, label: `${a.label} — ${a.streetLandmark}`, disabled: !a.ward.isEnabled,
                      detail: areaText(a) + (a.ward.isEnabled ? '' : ` · ${t('addresses.notServed')}`),
                    }))} />
                  <Button variant="link" label={t('book.addAddress')} onPress={() => router.push('/account/address?from=booking')} />
                </>
              )
        ) : (
          <View style={{ gap: space[3] }}>
            <AreaPicker value={area} onChange={(next) => { setArea(next); setSlot(null) }} />
            <AppText variant="small" tone="muted">{t('book.areaHelper')}</AppText>
          </View>
        )}
      </Card>

      {needsQuantity(service.priceBasis) && (
        <TextField keyboardType="number-pad" testID="quantity"
          label={service.priceBasis === 'PerHour' ? t('book.hours', { min: localDigits(minQuantity, lang) })
            : t('book.units', { unit: service.unitName ?? t('price.unit') })}
          value={quantityText} onChangeText={(v) => { setQuantityText(v); setSlot(null) }} helper={t('book.quantityHelper')}
          error={quantityValid ? undefined : t('book.quantityInvalid', { min: localDigits(minQuantity, lang), max: localDigits(service.maxQuantity, lang) })} />
      )}

      <Card>
        <AppText variant="h2">{t('book.when')}</AppText>
        <Chips label={t('book.day')} value={date} testID="day" onChange={(d) => { setDate(d); setSlot(null) }}
          options={Array.from({ length: days }, (_, i) => addDays(today, i)).map((d) => ({
            value: d, label: d === today ? t('book.today') : formatDay(d, lang) }))} />
        {wardId === undefined ? <AppText variant="small" tone="muted">{t('book.chooseWhereFirst')}</AppText>
          : slots.isPending ? <LoadingState />
          : slots.isError ? <ErrorState error={slots.error} onRetry={() => void slots.refetch()} />
          : open.length === 0 ? <EmptyState message={t('book.noSlotsDay')} />
          : (
            <Chips wrap label={t('book.time')} value={slot?.slotStartUtc} testID="slot"
              onChange={(start) => setSlot(open.find((s) => s.slotStartUtc === start) ?? null)}
              options={open.map((s) => ({ value: s.slotStartUtc, label: formatTime(s.slotStartUtc, lang),
                disabled: !s.hasAvailableProvider, detail: s.hasAvailableProvider ? undefined : t('book.noProvider') }))} />
          )}
        {slot && slots.data && (
          <AppText variant="small" tone="muted">
            {date === today
              ? t('book.respondSameDay', { minutes: localDigits(slots.data.responseWindows.sameDayMinutes, lang) })
              : t('book.respondScheduled', { hours: localDigits(Math.round(slots.data.responseWindows.scheduledMinutes / 60), lang) })}
          </AppText>
        )}
      </Card>

      <Card>
        <AppText variant="h2">{t('book.problem')}</AppText>
        <TextField label={t('book.describe')} helper={t('book.describeHelper')} maxLength={2000} multiline
          value={description} onChangeText={setDescription} testID="description" />
        {signedIn
          ? <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="BookingPhoto" />
          : <AppText variant="small" tone="muted">{t('photos.signInFirst')}</AppText>}
      </Card>
    </Screen>
  )
}
