import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { addressesKey } from '../account/queryKeys'
import { accountApi } from '../api/account'
import { bookingsApi, type PaymentMethod, type PricePreview } from '../api/bookings'
import { catalogApi } from '../api/catalog'
import { ApiError } from '../api/client'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, ChoiceGroup } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import { formatMoney } from '../format/format'
import { qtyText } from '../catalog/price'
import { localDigits } from '../i18n'
import { meKey } from '../auth/useMe'
import styles from './Booking.module.css'
import { clearDraft, loadDraft, providersUrl, updateDraft, type BookingDraft } from './draft'

/**
 * C-08 Review and send (step 3 of 3, signed in). Shows the provider, address, job, the server's price preview,
 * cancellation terms and payment method, then sends the booking request once (idempotency key). Nothing is paid now.
 */
export function ConfirmPage() {
  const { t } = useTranslation()
  const { serviceId = '' } = useParams()
  const draft = loadDraft(serviceId)

  if (!draft?.providerId) {
    return <EmptyState message={t('confirm.startAgain')}
      action={<Link className={buttonClass()} to={`/services/${serviceId}`}>{t('confirm.toService')}</Link>} />
  }
  if (!draft.description) {
    return <EmptyState message={t('confirm.describeFirst')}
      action={<Link className={buttonClass()} to={`/services/${serviceId}/book`}>{t('confirm.addDetails')}</Link>} />
  }
  return <ConfirmForm draft={draft as BookingDraft & { providerId: string; description: string }} />
}

function ConfirmForm({ draft }: { draft: BookingDraft & { providerId: string; description: string } }) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const location = useLocation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const lang = i18n.language
  const newAddressId = (location.state as { addressId?: string } | null)?.addressId
  const [addressId, setAddressId] = useState<string | undefined>(newAddressId ?? draft.addressId)
  const [payment, setPayment] = useState<PaymentMethod | ''>('')
  const [confirming, setConfirming] = useState(false)
  const [problem, setProblem] = useState<{ text: string; retry?: 'provider' | 'time' } | null>(null)
  const idempotencyKey = useRef(crypto.randomUUID())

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
      ...previewInput!, description: draft.description, uploadIds: (draft.photos ?? []).map((p) => p.uploadId),
      paymentMethod: payment as PaymentMethod, expectedEstimatedTotal: preview.data!.estimatedTotal,
    }, idempotencyKey.current),
    onSuccess: async (booking) => {
      clearDraft()
      await queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void queryClient.invalidateQueries({ queryKey: meKey })
      void navigate(`/bookings/${booking.publicId}`, { replace: true, state: { sentTo: name } })
    },
    onError: (error) => {
      setConfirming(false)
      idempotencyKey.current = crypto.randomUUID() // A refused request may be tried again with new details.
      if (!(error instanceof ApiError)) return setProblem({ text: errorText(t, error) })
      switch (error.code) {
        case 'PRICE_CHANGED':
          if (error.details.preview) queryClient.setQueryData(previewKey, error.details.preview as PricePreview)
          return setProblem({ text: t('confirm.priceChanged') })
        case 'SLOT_TAKEN':
        case 'PROVIDER_UNAVAILABLE':
        case 'COMPANY_NO_AVAILABLE_MEMBER':
          return setProblem({ text: t('confirm.noLongerFree', { name }), retry: 'provider' })
        case 'AREA_NOT_SERVED':
          return setProblem({ text: t('confirm.areaNotServed'), retry: 'time' })
        default:
          return setProblem({ text: errorText(t, error) })
      }
    },
  })

  function askToSend() {
    if (!address) return setProblem({ text: t('confirm.chooseAddress') })
    if (!payment) return setProblem({ text: t('confirm.choosePayment') })
    setProblem(null)
    setConfirming(true)
  }

  if (service.isPending || provider.isPending || addresses.isPending) return <LoadingState />
  const loadError = service.error ?? provider.error ?? addresses.error
  if (loadError) return <ErrorState error={loadError} />
  const s = service.data!
  const p = preview.data
  const qty = draft.quantity
  const backToResults = providersUrl(draft)
  const returnHere = { returnTo: location.pathname }

  return (
    <>
      <p className={styles.step}>{t('book.step', { n: localDigits(3, lang), total: localDigits(3, lang) })}</p>
      <h1>{t('confirm.title')}</h1>
      {problem && (
        <Banner tone="danger">
          <p>{problem.text}</p>
          {problem.retry && (
            <p>
              <Link to={backToResults}>{t('confirm.chooseAnotherProvider')}</Link>{' · '}
              <Link to={`/services/${draft.serviceId}/book`}>{t('confirm.pickAnotherTime')}</Link>
            </p>
          )}
        </Banner>
      )}

      <section className={styles.section}>
        <div className={styles.summary}>
          <span><strong>{name}</strong> · {t(`providers.${provider.data!.type === 'Company' ? 'company' : 'individual'}`)}</span>
          <Link to={backToResults}>{t('confirm.change')}</Link>
        </div>
      </section>

      <section className={styles.section} aria-labelledby="address-title">
        <h2 id="address-title">{t('confirm.address')}</h2>
        {wrongWard && <Banner tone="warning">{t('confirm.otherWard')} <Link to={`/services/${draft.serviceId}/book`}>{t('confirm.pickAnotherTime')}</Link></Banner>}
        {inWard.length === 0 ? (
          <EmptyState message={t('confirm.noAddressInArea')}
            action={<Link className={buttonClass()} to="/account/addresses/new" state={returnHere}>{t('book.addAddress')}</Link>} />
        ) : (
          <>
            <ul className={styles.options}>
              {inWard.map((a) => (
                <li key={a.addressId}>
                  <label className={styles.option}>
                    <input type="radio" name="address" checked={address?.addressId === a.addressId}
                      onChange={() => { setAddressId(a.addressId); updateDraft(draft.serviceId, { addressId: a.addressId }) }} />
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

      <section className={styles.section} aria-labelledby="job-title">
        <h2 id="job-title">{t('confirm.job')}</h2>
        <dl className={styles.facts}>
          <dt>{t('confirm.service')}</dt><dd>{s.name}{qty ? ` · ${qtyText(t, qty, s.priceBasis, s.unitName, lang)}` : ''}</dd>
          <dt>{t('confirm.when')}</dt><dd>{formatDayTime(draft.slotStartUtc, lang)}</dd>
          <dt>{t('confirm.problem')}</dt><dd style={{ whiteSpace: 'pre-line' }}>{draft.description}</dd>
          {(draft.photos?.length ?? 0) > 0 && <><dt>{t('photos.summary')}</dt><dd>{draft.photos!.map((ph) => ph.name).join(', ')}</dd></>}
        </dl>
        <Link to={`/services/${draft.serviceId}/book`}>{t('common.edit')}</Link>
      </section>

      <section className={styles.section} aria-labelledby="price-title">
        <h2 id="price-title">{t('confirm.price')}</h2>
        {!address ? <p className={formStyles.helper}>{t('confirm.priceAfterAddress')}</p>
          : preview.isPending ? <LoadingState /> : preview.isError
            ? <ErrorState error={preview.error} onRetry={() => void preview.refetch()} />
            : p && (
              <div className={styles.priceBox}>
                <ul className={styles.lines}>
                  {p.lines.map((line) => <li key={line.label}><span>{line.label}</span><span>{formatMoney(line.amount, lang)}</span></li>)}
                  <li className={styles.total}><span>{t('confirm.estimatedTotal')}</span><span>{formatMoney(p.estimatedTotal, lang)}</span></li>
                </ul>
                {p.isStartingPrice && <p>{t('confirm.startingPrice')}</p>}
                {p.visitFee !== null && (
                  <p>{t('confirm.visitFee', { money: formatMoney(p.visitFee, lang) })}{p.visitFeeDisclosure ? ` ${p.visitFeeDisclosure}` : ''}</p>
                )}
                <p>{t('service.payAfter')}</p>
              </div>
            )}
      </section>

      {p && (
        <section className={styles.section} aria-labelledby="cancel-title">
          <h2 id="cancel-title">{t('service.cancellation')}</h2>
          <p>{p.cancellation.feeAfter > 0
            ? t('confirm.cancelTerms', { name, money: formatMoney(p.cancellation.feeAfter, lang) })
            : t('confirm.cancelFree', { name })}</p>
        </section>
      )}

      <section className={styles.section}>
        <ChoiceGroup legend={t('confirm.payment')} name="payment" value={payment}
          onChange={(v) => setPayment(v as PaymentMethod)}
          options={[{ value: 'Cash', label: t('confirm.cash') }, { value: 'Online', label: t('confirm.online') }]} />
        <p className={formStyles.helper}>{t('confirm.paymentHelper')}</p>
      </section>

      {p && <p>{t('confirm.respondBy', { name, when: formatDayTime(p.providerResponseDueAtUtc, lang) })}</p>}

      {confirming && p ? (
        <ConfirmBox message={t('confirm.sure', { name, money: formatMoney(p.estimatedTotal, lang) })}
          confirmLabel={t('confirm.send')} busy={send.isPending} onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <Button onClick={askToSend} disabled={!online || !p}>{t('confirm.send')}</Button>
      )}
      {!online && <p className={formStyles.helper}>{t('service.offline')}</p>}
    </>
  )
}
