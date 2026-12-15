import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { AreaPicker, type AreaPath } from '../account/AreaPicker'
import { useNow } from '../account/useNow'
import { addressesKey } from '../account/queryKeys'
import { accountApi } from '../api/account'
import { catalogApi, type ServiceDetail, type Slot } from '../api/catalog'
import { useSession } from '../api/session'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { Banner, TextArea, TextField } from '../components/Form'
import { PhotoPicker } from '../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../components/photos'
import { formStyles } from '../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { addDays, formatTime, nepalToday } from '../format/format'
import { formatDay } from '../format/dates'
import { localDigits, westernDigits } from '../i18n'
import { needsQuantity } from '../catalog/price'
import styles from './Booking.module.css'
import { loadDraft, providersUrl, saveDraft } from './draft'

const days = 14

/**
 * C-05, first part: where (a saved address, or an area for visitors), when (next 14 days, slots that show whether
 * any provider is free), how many units or hours, the problem and photos (photos need sign-in: uploads belong to an account).
 */
export function WhereWhenPage() {
  const { i18n } = useTranslation()
  const { serviceId = '' } = useParams()
  const service = useQuery({ queryKey: ['service', serviceId, i18n.language], queryFn: () => catalogApi.service(serviceId) })
  if (service.isPending) return <LoadingState />
  if (service.isError) return <ErrorState error={service.error} onRetry={() => void service.refetch()} />
  return <WhereWhenForm service={service.data} />
}

function WhereWhenForm({ service }: { service: ServiceDetail }) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const location = useLocation()
  const newAddressId = (location.state as { addressId?: string } | null)?.addressId
  const online = useOnline()
  const signedIn = useSession().status === 'signedIn'
  const draft = loadDraft(service.serviceId)
  const today = nepalToday()

  const [addressId, setAddressId] = useState<string | undefined>(newAddressId ?? draft?.addressId)
  const [area, setArea] = useState<AreaPath>({ wardId: draft && !draft.addressId ? draft.wardId : undefined })
  const [date, setDate] = useState(draft?.date && draft.date >= today ? draft.date : today)
  const [slot, setSlot] = useState<Slot | null>(() => draft?.slotStartUtc && draft.date >= today
    ? { slotStartUtc: draft.slotStartUtc, slotEndUtc: draft.slotEndUtc, localStart: '', hasAvailableProvider: true } : null)
  const minQuantity = service.priceBasis === 'PerHour' ? Math.ceil(service.minHours ?? 1) : 1
  const [quantityText, setQuantityText] = useState(String(draft?.quantity ?? minQuantity))
  const [description, setDescription] = useState(draft?.description ?? '')
  const [photos, setPhotos] = useState<PickedPhoto[]>(() => (draft?.photos ?? []).map((p) => ({ key: p.uploadId, name: p.name, uploadId: p.uploadId, status: 'done' as const })))
  const [problem, setProblem] = useState<string | null>(null)

  const addresses = useQuery({ queryKey: addressesKey, queryFn: accountApi.addresses, enabled: signedIn })
  // Until the customer picks one: the main address, or the only address we serve.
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

  function submit(event: FormEvent) {
    event.preventDefault()
    const missing = !wardId ? t('book.chooseWhere') : !quantityValid ? t('book.quantityInvalid', {
      min: localDigits(minQuantity, i18n.language), max: localDigits(service.maxQuantity, i18n.language) })
      : !slot ? t('book.chooseSlot') : !description.trim() ? t('book.describeRequired')
        : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (missing || !wardId || !slot) return
    const next = {
      serviceId: service.serviceId, wardId, addressId: signedIn ? chosenAddress?.addressId : undefined, date,
      slotStartUtc: slot.slotStartUtc, slotEndUtc: slot.slotEndUtc, quantity, description: description.trim(),
      photos: photos.map((p) => ({ uploadId: p.uploadId!, name: p.name })),
    }
    saveDraft(next)
    void navigate(providersUrl(next))
  }

  const sameDay = date === today
  return (
    <form onSubmit={submit} noValidate>
      <p className={styles.step}>{t('book.step', { n: localDigits(1, i18n.language), total: localDigits(3, i18n.language) })}</p>
      <h1>{t('book.title', { service: service.name })}</h1>
      {problem && <Banner tone="danger">{problem}</Banner>}

      <section className={styles.section} aria-labelledby="where-title">
        <h2 id="where-title">{t('book.where')}</h2>
        {signedIn ? (
          addresses.isPending ? <LoadingState /> : addresses.isError
            ? <ErrorState error={addresses.error} onRetry={() => void addresses.refetch()} />
            : addresses.data.items.length === 0
              ? <EmptyState message={t('book.noAddresses')}
                  action={<Link className={buttonClass()} to="/account/addresses/new" state={{ returnTo: location.pathname }}>{t('addresses.add')}</Link>} />
              : (
                <>
                  <ul className={styles.options}>
                    {addresses.data.items.map((a) => (
                      <li key={a.addressId}>
                        <label className={styles.option}>
                          <input type="radio" name="address" disabled={!a.ward.isEnabled}
                            checked={chosenAddress?.addressId === a.addressId}
                            onChange={() => { setAddressId(a.addressId); setSlot(null) }} />
                          <span>
                            <strong>{a.label}</strong> — {a.streetLandmark}<br />
                            <span className={formStyles.helper}>
                              {t('addresses.area', { municipality: a.ward.municipality.name,
                                ward: localDigits(a.ward.wardNo, i18n.language), district: a.ward.district.name })}
                              {!a.ward.isEnabled && ` · ${t('addresses.notServed')}`}
                            </span>
                          </span>
                        </label>
                      </li>
                    ))}
                  </ul>
                  <p><Link to="/account/addresses/new" state={{ returnTo: location.pathname }}>{t('book.addAddress')}</Link></p>
                </>
              )
        ) : (
          <div className={formStyles.form}>
            <AreaPicker value={area} onChange={(next) => { setArea(next); setSlot(null) }} language={i18n.language} />
            <p className={formStyles.helper}>{t('book.areaHelper')}</p>
          </div>
        )}
      </section>

      {needsQuantity(service.priceBasis) && (
        <section className={styles.section} style={{ maxWidth: 320 }}>
          <TextField inputMode="numeric"
            label={service.priceBasis === 'PerHour'
              ? t('book.hours', { min: localDigits(minQuantity, i18n.language) })
              : t('book.units', { unit: service.unitName ?? t('price.unit') })}
            value={quantityText} onChange={(e) => { setQuantityText(e.target.value); setSlot(null) }}
            helper={t('book.quantityHelper')}
            error={quantityValid ? undefined : t('book.quantityInvalid', {
              min: localDigits(minQuantity, i18n.language), max: localDigits(service.maxQuantity, i18n.language) })} />
        </section>
      )}

      <section className={styles.section} aria-labelledby="when-title">
        <h2 id="when-title">{t('book.when')}</h2>
        <div className={styles.days} role="group" aria-label={t('book.day')}>
          {Array.from({ length: days }, (_, i) => addDays(today, i)).map((day) => (
            <button key={day} type="button" className={styles.chip} aria-pressed={day === date}
              onClick={() => { setDate(day); setSlot(null) }}>
              {day === today ? t('book.today') : formatDay(day, i18n.language)}
            </button>
          ))}
        </div>
        {wardId === undefined ? <p className={formStyles.helper}>{t('book.chooseWhereFirst')}</p>
          : slots.isPending ? <LoadingState /> : slots.isError
            ? <ErrorState error={slots.error} onRetry={() => void slots.refetch()} />
            : <SlotGrid slots={slots.data.slots} chosen={slot} onChoose={setSlot} />}
        {slot && slots.data && (
          <p className={formStyles.helper}>
            {sameDay
              ? t('book.respondSameDay', { minutes: localDigits(slots.data.responseWindows.sameDayMinutes, i18n.language) })
              : t('book.respondScheduled', { hours: localDigits(Math.round(slots.data.responseWindows.scheduledMinutes / 60), i18n.language) })}
          </p>
        )}
      </section>

      <section className={styles.section} aria-labelledby="problem-title">
        <h2 id="problem-title">{t('book.problem')}</h2>
        <div className={formStyles.form}>
          <TextArea label={t('book.describe')} helper={t('book.describeHelper')} maxLength={2000} value={description}
            onChange={(e) => setDescription(e.target.value)} />
          {signedIn
            ? <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="BookingPhoto" />
            : <p className={formStyles.helper}>{t('photos.signInFirst')}</p>}
        </div>
      </section>

      <Button type="submit" disabled={!online}>{t('book.seeProviders')}</Button>
      {!online && <p className={formStyles.helper}>{t('service.offline')}</p>}
    </form>
  )
}

function SlotGrid({ slots, chosen, onChoose }: { slots: Slot[]; chosen: Slot | null; onChoose: (slot: Slot) => void }) {
  const { t, i18n } = useTranslation()
  const now = useNow()
  const open = slots.filter((s) => Date.parse(s.slotStartUtc) > now)
  if (open.length === 0) return <EmptyState message={t('book.noSlotsDay')} />
  return (
    <div className={styles.slots} role="group" aria-label={t('book.time')}>
      {open.map((s) => (
        <button key={s.slotStartUtc} type="button" className={styles.slot} disabled={!s.hasAvailableProvider}
          aria-pressed={chosen?.slotStartUtc === s.slotStartUtc} onClick={() => onChoose(s)}>
          {formatTime(s.slotStartUtc, i18n.language)}
          {!s.hasAvailableProvider && <small>{t('book.noProvider')}</small>}
        </button>
      ))}
    </div>
  )
}
