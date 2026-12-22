import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useFocusEffect, useLocalSearchParams } from 'expo-router'
import { useCallback, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { accountApi } from '../../api/account'
import { catalogApi, type ServiceDetail } from '../../api/catalog'
import { ApiError, newIdempotencyKey } from '../../api/client'
import { addressesKey } from '../../api/queryKeys'
import { quotesApi, type TimeOfDay } from '../../api/quotes'
import { newAddress } from '../../booking/draft'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { ChoiceList } from '../../components/Choice'
import { ConfirmBox } from '../../components/ConfirmBox'
import { PhotoPicker } from '../../components/PhotoPicker'
import { Screen } from '../../components/Screen'
import { Section } from '../../components/Section'
import { SelectField } from '../../components/SelectField'
import { SignedInOnly } from '../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { TextField } from '../../components/TextField'
import { localDigits, westernDigits } from '../../i18n'
import { errorText, fieldErrorText } from '../../lib/errorText'
import { flash, requestSentKey } from '../../lib/flash'
import { addDays, formatDay, nepalToday } from '../../lib/format'
import { photosReady, type PickedPhoto } from '../../lib/photos'
import { useOnline } from '../../lib/useOnline'
import { AppText } from '../../components/AppText'

const maxDaysAhead = 60
const timesOfDay: TimeOfDay[] = ['Any', 'Morning', 'Afternoon', 'Evening']

/** A Nepal calendar day as UTC: its start, or its last minute (Nepal is UTC+05:45). */
const dayStartUtc = (day: string) => new Date(`${day}T00:00:00+05:45`).toISOString()
const dayEndUtc = (day: string) => new Date(`${day}T23:59:00+05:45`).toISOString()

export default function QuoteFormScreen() {
  return <SignedInOnly><QuoteFormLoader /></SignedInOnly>
}

function QuoteFormLoader() {
  const { i18n } = useTranslation()
  const { serviceId } = useLocalSearchParams<{ serviceId: string }>()
  const service = useQuery({ queryKey: ['service', serviceId, i18n.language], queryFn: () => catalogApi.service(serviceId) })
  if (service.isPending) return <Screen back><LoadingState /></Screen>
  if (service.isError) return <Screen back><ErrorState error={service.error} onRetry={() => void service.refetch()} /></Screen>
  return <QuoteForm service={service.data} />
}

/**
 * C-09 Get quotes: describe the job, photos, address, preferred days and time of day, optional budget. The server
 * invites up to 5 providers who serve the area; they see the area, not the exact address (D-026). The form stays
 * open under "Add a new address", so nothing typed is lost.
 */
function QuoteForm({ service }: { service: ServiceDetail }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const queryClient = useQueryClient()
  const today = nepalToday()
  const [description, setDescription] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [addressId, setAddressId] = useState<string | undefined>()
  const [from, setFrom] = useState(today)
  const [to, setTo] = useState(addDays(today, 7))
  const [timeOfDay, setTimeOfDay] = useState<TimeOfDay>('Any')
  const [budget, setBudget] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const [confirming, setConfirming] = useState(false)
  const idempotencyKey = useRef(newIdempotencyKey())
  useFocusEffect(useCallback(() => {
    const added = newAddress.take()
    if (added) setAddressId(added)
  }, []))

  const addresses = useQuery({ queryKey: addressesKey, queryFn: accountApi.addresses })
  const usable = addresses.data?.items.filter((a) => a.ward.isEnabled) ?? []
  const address = usable.find((a) => a.addressId === addressId)
    ?? (addressId === undefined ? usable.find((a) => a.isDefault) ?? (usable.length === 1 ? usable[0] : undefined) : undefined)
  const budgetValue = budget.trim() === '' ? undefined : Number(westernDigits(budget.trim()).replace(/,/g, ''))

  const send = useMutation({
    meta: { blocking: 'mobile.busy.sendingRequest' },
    mutationFn: () => {
      // A request can't start in the past: from today means from a minute from now.
      const fromUtc = new Date(Math.max(Date.parse(dayStartUtc(from)), Date.now() + 60_000)).toISOString()
      return quotesApi.create({
        serviceId: service.serviceId, description: description.trim(), addressId: address!.addressId,
        uploadIds: photos.map((p) => p.uploadId!), preferredFromUtc: fromUtc, preferredToUtc: dayEndUtc(to),
        preferredTimeOfDay: timeOfDay, budgetMax: budgetValue,
      }, idempotencyKey.current)
    },
    onSuccess: async (created) => {
      await queryClient.invalidateQueries({ queryKey: ['job-requests'] })
      flash.set(requestSentKey(created.publicId), true)
      router.replace(`/quotes/${created.publicId}`)
    },
    onError: (error) => {
      setConfirming(false)
      idempotencyKey.current = newIdempotencyKey()
      if (error instanceof ApiError && error.code === 'AREA_NOT_SERVED') return setProblem(t('confirm.areaNotServed'))
      setProblem(fieldErrorText(t, error, 'preferredFromUtc') ?? errorText(t, error))
    },
  })

  function askToSend() {
    if (description.trim().length < 10) return setProblem(t('quoteForm.describeMore'))
    if (!address) return setProblem(t('confirm.chooseAddress'))
    if (to < from) return setProblem(t('quoteForm.datesOrder'))
    if (budgetValue !== undefined && !(budgetValue > 0)) return setProblem(t('quoteForm.budgetInvalid'))
    if (!photosReady(photos)) return setProblem(t('book.waitForUploads'))
    setProblem(null)
    setConfirming(true)
  }

  const title = t('quoteForm.title', { service: service.name })
  if (service.bookingMode === 'FixedPrice') {
    return (
      <Screen back title={title}>
        <EmptyState message={t('quoteForm.fixedOnly')} action={{ label: t('confirm.toService'), onPress: () => router.back() }} />
      </Screen>
    )
  }
  if (addresses.isPending) return <Screen back title={title}><LoadingState /></Screen>
  if (addresses.isError) return <Screen back title={title}><ErrorState error={addresses.error} onRetry={() => void addresses.refetch()} /></Screen>
  const addAddress = () => router.push({ pathname: '/account/address', params: { from: 'booking' } })
  const days = Array.from({ length: maxDaysAhead + 1 }, (_, i) => addDays(today, i))
  const dayOptions = (first: string) => days.filter((d) => d >= first).map((d) => ({ value: d, label: formatDay(d, lang) }))

  return (
    <Screen back title={title}
      footer={confirming
        ? <ConfirmBox message={t('quoteForm.sure')} confirmLabel={t('quoteForm.send')} busy={send.isPending}
            onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
        : <>
            <Button label={t('quoteForm.send')} onPress={askToSend} disabled={!online} testID="send-request" />
            {!online && <AppText variant="small" tone="muted">{t('service.offline')}</AppText>}
          </>}>
      {problem && <Banner tone="danger">{problem}</Banner>}

      <Section>
        <TextField label={t('quoteForm.describe')} helper={t('quoteForm.describeHelper')} maxLength={2000} multiline
          value={description} onChangeText={setDescription} testID="description" />
        <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="BookingPhoto" />
      </Section>

      <Section title={t('book.where')}>
        {usable.length === 0
          ? <EmptyState message={t('quoteForm.addAddressFirst')} action={{ label: t('book.addAddress'), onPress: addAddress }} />
          : (
            <>
              <ChoiceList hideLabel label={t('book.where')} value={address?.addressId} onChange={setAddressId} testID="address"
                options={usable.map((a) => ({
                  value: a.addressId, label: `${a.label} — ${a.streetLandmark}`,
                  detail: t('addresses.area', { municipality: a.ward.municipality.name, ward: localDigits(a.ward.wardNo, lang), district: a.ward.district.name }),
                }))} />
              <Button variant="link" label={t('book.addAddress')} onPress={addAddress} />
            </>
          )}
      </Section>

      <Section title={t('quoteForm.when')}>
        <SelectField label={t('quoteForm.from')} value={from} options={dayOptions(today)} testID="from"
          onChange={(d) => { setFrom(d); if (to < d) setTo(d) }} />
        <SelectField label={t('quoteForm.to')} value={to} options={dayOptions(from)} onChange={setTo} testID="to" />
        <ChoiceList label={t('quoteForm.timeOfDay')} value={timeOfDay} onChange={(v) => setTimeOfDay(v as TimeOfDay)} testID="time-of-day"
          options={timesOfDay.map((v) => ({ value: v, label: t(`timeOfDay.${v}`) }))} />
      </Section>

      <Section>
        <TextField label={t('quoteForm.budget')} keyboardType="number-pad" prefix={lang === 'ne' ? 'रु.' : 'Rs.'} value={budget}
          helper={t('quoteForm.budgetHelper')} onChangeText={setBudget} testID="budget" />
      </Section>

      <Banner tone="info">{t('quoteForm.howItWorks')}</Banner>
    </Screen>
  )
}
