import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { addressesKey } from '../account/queryKeys'
import { accountApi } from '../api/account'
import { catalogApi, type ServiceDetail } from '../api/catalog'
import { ApiError } from '../api/client'
import { quotesApi, type TimeOfDay } from '../api/quotes'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, ChoiceGroup, TextArea, TextField } from '../components/Form'
import { PhotoPicker } from '../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../components/photos'
import { formStyles } from '../components/formStyles'
import { errorText, fieldErrorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDay } from '../format/dates'
import { addDays, nepalToday } from '../format/format'
import { localDigits, westernDigits } from '../i18n'
import styles from './Quotes.module.css'

const maxDaysAhead = 60
const timesOfDay: TimeOfDay[] = ['Any', 'Morning', 'Afternoon', 'Evening']

/** What the customer has typed so far, kept in this browser tab so "Add a new address" does not lose it. */
interface QuoteDraft {
  serviceId: string
  description: string
  photos: { uploadId: string; name: string }[]
  addressId?: string
  from: string
  to: string
  timeOfDay: TimeOfDay
  budget: string
}
const draftKey = 'wm.quoteDraft'

function loadDraft(serviceId: string): QuoteDraft | null {
  try {
    const draft = JSON.parse(sessionStorage.getItem(draftKey) ?? 'null') as QuoteDraft | null
    return draft?.serviceId === serviceId ? draft : null
  } catch {
    return null
  }
}
function saveDraft(draft: QuoteDraft | null) {
  try {
    if (draft) sessionStorage.setItem(draftKey, JSON.stringify(draft))
    else sessionStorage.removeItem(draftKey)
  } catch {
    // Storage blocked: the form still works, it just isn't kept when leaving the page.
  }
}

/** A Nepal calendar day as UTC: its start, or its last minute (Nepal is UTC+05:45). */
const dayStartUtc = (day: string) => new Date(`${day}T00:00:00+05:45`).toISOString()
const dayEndUtc = (day: string) => new Date(`${day}T23:59:00+05:45`).toISOString()

/**
 * C-09 Get quotes: describe the job, photos, address, preferred days and time of day, optional budget. The server
 * invites up to 5 providers who serve the area; they see the area, not the exact address (D-026).
 */
export function QuoteRequestFormPage() {
  const { i18n } = useTranslation()
  const { serviceId = '' } = useParams()
  const service = useQuery({ queryKey: ['service', serviceId, i18n.language], queryFn: () => catalogApi.service(serviceId) })
  // Start loading the saved addresses at the same time, so the form needs one wait instead of two in a row.
  useQuery({ queryKey: addressesKey, queryFn: accountApi.addresses })
  if (service.isPending) return <LoadingState />
  if (service.isError) return <ErrorState error={service.error} onRetry={() => void service.refetch()} />
  return <QuoteRequestForm service={service.data} />
}

function QuoteRequestForm({ service }: { service: ServiceDetail }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const navigate = useNavigate()
  const location = useLocation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const today = nepalToday()
  const draft = loadDraft(service.serviceId)
  const newAddressId = (location.state as { addressId?: string } | null)?.addressId

  const [description, setDescription] = useState(draft?.description ?? '')
  const [photos, setPhotos] = useState<PickedPhoto[]>(() => (draft?.photos ?? [])
    .map((p) => ({ key: p.uploadId, name: p.name, uploadId: p.uploadId, status: 'done' as const })))
  const [addressId, setAddressId] = useState<string | undefined>(newAddressId ?? draft?.addressId)
  const [from, setFrom] = useState(draft && draft.from >= today ? draft.from : today)
  const [to, setTo] = useState(draft && draft.to >= today ? draft.to : addDays(today, 7))
  const [timeOfDay, setTimeOfDay] = useState<TimeOfDay>(draft?.timeOfDay ?? 'Any')
  const [budget, setBudget] = useState(draft?.budget ?? '')
  const [problem, setProblem] = useState<string | null>(null)
  const [confirming, setConfirming] = useState(false)
  const idempotencyKey = useRef(crypto.randomUUID())

  const addresses = useQuery({ queryKey: addressesKey, queryFn: accountApi.addresses })
  const usable = addresses.data?.items.filter((a) => a.ward.isEnabled) ?? []
  const address = usable.find((a) => a.addressId === addressId)
    ?? (addressId === undefined ? usable.find((a) => a.isDefault) ?? (usable.length === 1 ? usable[0] : undefined) : undefined)

  useEffect(() => {
    saveDraft({
      serviceId: service.serviceId, description, addressId: address?.addressId, from, to, timeOfDay, budget,
      photos: photos.filter((p) => p.uploadId).map((p) => ({ uploadId: p.uploadId!, name: p.name })),
    })
  }, [service.serviceId, description, address?.addressId, from, to, timeOfDay, budget, photos])

  const budgetValue = budget.trim() === '' ? undefined : Number(westernDigits(budget.trim()).replace(/,/g, ''))

  const send = useMutation({
    mutationFn: () => {
      const now = Date.now()
      // A request can't start in the past: from today means from a minute from now.
      const fromUtc = new Date(Math.max(Date.parse(dayStartUtc(from)), now + 60_000)).toISOString()
      return quotesApi.create({
        serviceId: service.serviceId, description: description.trim(), addressId: address!.addressId,
        uploadIds: photos.map((p) => p.uploadId!), preferredFromUtc: fromUtc, preferredToUtc: dayEndUtc(to),
        preferredTimeOfDay: timeOfDay, budgetMax: budgetValue,
      }, idempotencyKey.current)
    },
    onSuccess: async (created) => {
      saveDraft(null)
      await queryClient.invalidateQueries({ queryKey: ['job-requests'] })
      void navigate(`/quotes/${created.publicId}`, { replace: true, state: { sent: created.invitedCount } })
    },
    onError: (error) => {
      setConfirming(false)
      idempotencyKey.current = crypto.randomUUID()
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

  if (service.bookingMode === 'FixedPrice') {
    return <EmptyState message={t('quoteForm.fixedOnly')}
      action={<Link className={buttonClass()} to={`/services/${service.serviceId}`}>{t('confirm.toService')}</Link>} />
  }
  if (addresses.isPending) return <LoadingState />
  if (addresses.isError) return <ErrorState error={addresses.error} onRetry={() => void addresses.refetch()} />
  const returnHere = { returnTo: location.pathname }
  const last = addDays(today, maxDaysAhead)

  return (
    <>
      <h1>{t('quoteForm.title', { service: service.name })}</h1>
      {problem && <Banner tone="danger">{problem}</Banner>}

      <section className={styles.card}>
        <TextArea label={t('quoteForm.describe')} helper={t('quoteForm.describeHelper')} maxLength={2000}
          value={description} onChange={(e) => setDescription(e.target.value)} />
        <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="BookingPhoto" />
      </section>

      <section className={styles.card} aria-labelledby="where-title">
        <h2 id="where-title">{t('book.where')}</h2>
        {usable.length === 0 ? (
          <EmptyState message={t('quoteForm.addAddressFirst')}
            action={<Link className={buttonClass()} to="/account/addresses/new" state={returnHere}>{t('book.addAddress')}</Link>} />
        ) : (
          <>
            <ul className={styles.options}>
              {usable.map((a) => (
                <li key={a.addressId}>
                  <label className={styles.option}>
                    <input type="radio" name="address" checked={address?.addressId === a.addressId}
                      onChange={() => setAddressId(a.addressId)} />
                    <span><strong>{a.label}</strong> — {a.streetLandmark}<br />
                      <span className={formStyles.helper}>{t('addresses.area', { municipality: a.ward.municipality.name,
                        ward: localDigits(a.ward.wardNo, lang), district: a.ward.district.name })}</span></span>
                  </label>
                </li>
              ))}
            </ul>
            <p><Link to="/account/addresses/new" state={returnHere}>{t('book.addAddress')}</Link></p>
          </>
        )}
      </section>

      <section className={styles.card} aria-labelledby="when-title">
        <h2 id="when-title">{t('quoteForm.when')}</h2>
        <div className={styles.dates}>
          <TextField label={t('quoteForm.from')} type="date" min={today} max={last} value={from}
            helper={formatDay(from, lang)} onChange={(e) => { setFrom(e.target.value); if (to < e.target.value) setTo(e.target.value) }} />
          <TextField label={t('quoteForm.to')} type="date" min={from} max={last} value={to}
            helper={formatDay(to, lang)} onChange={(e) => setTo(e.target.value)} />
        </div>
        <ChoiceGroup legend={t('quoteForm.timeOfDay')} name="timeOfDay" value={timeOfDay}
          onChange={(v) => setTimeOfDay(v as TimeOfDay)}
          options={timesOfDay.map((v) => ({ value: v, label: t(`timeOfDay.${v}`) }))} />
      </section>

      <section className={styles.card}>
        <TextField label={t('quoteForm.budget')} inputMode="numeric" prefix={lang === 'ne' ? 'रु.' : 'Rs.'} value={budget} helper={t('quoteForm.budgetHelper')}
          onChange={(e) => setBudget(e.target.value)} />
      </section>

      <Banner tone="info">{t('quoteForm.howItWorks')}</Banner>

      {confirming ? (
        <ConfirmBox message={t('quoteForm.sure')} confirmLabel={t('quoteForm.send')} busy={send.isPending}
          onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <Button onClick={askToSend} disabled={!online}>{t('quoteForm.send')}</Button>
      )}
      {!online && <p className={formStyles.helper}>{t('service.offline')}</p>}
    </>
  )
}
