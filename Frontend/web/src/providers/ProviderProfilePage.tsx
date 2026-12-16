import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { chooseProvider } from '../booking/draft'
import { useOnline } from '../components/useOnline'
import { catalogApi } from '../api/catalog'
import { rateText } from '../catalog/price'
import { Button } from '../components/Button'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDayTime, formatMonthYear } from '../format/dates'
import { addDays, formatNumber, nepalDateOf } from '../format/format'
import { localDigits } from '../i18n'
import { ProviderReviews } from '../reviews/ProviderReviews'
import { Badges, Rating } from './ProviderBits'
import styles from './Providers.module.css'

/**
 * C-07 Provider public profile: labels with what was checked, rating, jobs, services and rates, areas served, and
 * (when opened from results) the next free times for that service. Never shows phone, full name or address
 * (FR-WRK-011). Reviews: newest five, then more on request (step 5.6). Opened from results, it offers "Select" for that booking.
 */
export function ProviderProfilePage() {
  const { t, i18n } = useTranslation()
  const { providerId = '' } = useParams()
  const [params] = useSearchParams()
  const serviceId = params.get('service') ?? undefined
  const wardId = params.get('wardId') ? Number(params.get('wardId')) : undefined
  const start = params.get('start') ?? undefined
  const [allAreas, setAllAreas] = useState(false)
  const navigate = useNavigate()
  const online = useOnline()

  const profile = useQuery({
    queryKey: ['provider', providerId, i18n.language], queryFn: () => catalogApi.provider(providerId),
  })
  const from = start ? nepalDateOf(start) : undefined
  const free = useQuery({
    queryKey: ['provider-free', providerId, serviceId, wardId, from],
    queryFn: () => catalogApi.freeSlots(providerId, serviceId!, wardId!, from!, addDays(from!, 13),
      params.get('quantity') ? Number(params.get('quantity')) : undefined),
    enabled: Boolean(serviceId && wardId && from),
  })

  if (profile.isPending) return <LoadingState />
  if (profile.isError) return <ErrorState error={profile.error} onRetry={() => void profile.refetch()} />
  const p = profile.data
  const back = serviceId && start ? `/services/${serviceId}/providers?${new URLSearchParams({
    wardId: String(wardId), start, end: params.get('end') ?? '', ...(params.get('quantity') ? { quantity: params.get('quantity')! } : {}),
  }).toString()}` : null
  const areas = allAreas ? p.areas : p.areas.slice(0, 5)

  return (
    <>
      {back && <Link className={styles.crumb} to={back}>{t('provider.backToResults')}</Link>}
      <div className={styles.top} style={{ marginBottom: 'var(--space-3)' }}>
        {p.photo ? <img className={`${styles.avatar} ${styles.bigAvatar}`} src={p.photo.url} alt="" />
          : <span className={`${styles.avatar} ${styles.bigAvatar}`} aria-hidden="true">{p.displayName.charAt(0)}</span>}
        <div>
          <h1 style={{ margin: 0 }}>{p.displayName}</h1>
          <p className={styles.meta}>
            <span>{t(`providers.${p.type === 'Company' ? 'company' : 'individual'}`)}</span>
            {p.memberSince && <span>{t('provider.memberSince', { date: formatMonthYear(p.memberSince, i18n.language) })}</span>}
          </p>
        </div>
      </div>
      {!p.isBookable && <p className={styles.meta}>{t('provider.notTakingBookings')}</p>}
      <Badges explain badges={p.badges} />
      <p className={styles.meta}>
        <Rating average={p.ratingAverage} count={p.ratingCount} isNew={p.isNew} />
        <span>{t('provider.jobs', { count: p.completedJobCount, n: formatNumber(p.completedJobCount, i18n.language) })}</span>
      </p>
      {p.bio && <p style={{ whiteSpace: 'pre-line' }}>{p.bio}</p>}

      <section className="section" aria-labelledby="rates-title" style={{ marginTop: 'var(--space-6)' }}>
        <h2 id="rates-title">{t('provider.services')}</h2>
        {p.services.length === 0 ? <p>{t('provider.noServices')}</p> : (
          <ul className={styles.rows}>
            {p.services.map((s) => (
              <li key={s.serviceId}>
                <span>{s.name}<br /><span className={styles.meta}>{s.categoryName}</span></span>
                <span className={styles.price} style={{ margin: 0, textAlign: 'end' }}>
                  {s.rate === null ? t('price.byQuote') : rateText(t, s.rate, s.priceBasis, s.unitName, i18n.language)}
                  {s.priceBasis === 'PerHour' && s.minHours ? <><br /><span className={styles.meta}>{t('provider.minHours', { n: formatNumber(s.minHours, i18n.language) })}</span></> : null}
                </span>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section aria-labelledby="areas-title" style={{ marginTop: 'var(--space-6)' }}>
        <h2 id="areas-title">{t('provider.areas')}</h2>
        <ul className={styles.rows}>
          {areas.map((a) => (
            <li key={a.municipalityId}>
              <span>{a.municipalityName}</span>
              <span className={styles.meta}>{t('provider.wards', { list: a.wardNos.map((w) => localDigits(w, i18n.language)).join(', ') })}</span>
            </li>
          ))}
        </ul>
        {p.areas.length > 5 && !allAreas && <Button variant="secondary" onClick={() => setAllAreas(true)}>{t('provider.showAll')}</Button>}
      </section>

      {serviceId && wardId && from && (
        <section aria-labelledby="free-title" style={{ marginTop: 'var(--space-6)' }}>
          <h2 id="free-title">{t('provider.nextAvailable')}</h2>
          {free.isPending ? <LoadingState /> : free.isError
            ? <ErrorState error={free.error} onRetry={() => void free.refetch()} />
            : free.data.items.length === 0 ? <EmptyState message={t('provider.noFreeSlots')} /> : (
              <ul className={styles.slots}>
                {free.data.items.map((s) => <li key={s.slotStartUtc}>{formatDayTime(s.slotStartUtc, i18n.language)}</li>)}
              </ul>
            )}
        </section>
      )}

      {serviceId && wardId && start && p.isBookable && (
        <div style={{ marginTop: 'var(--space-6)' }}>
          <Button disabled={!online} onClick={() => void navigate(chooseProvider(params.toString(), p.providerId))}>
            {t('provider.select', { name: p.displayName })}
          </Button>
        </div>
      )}

      <section aria-labelledby="reviews-title" style={{ marginTop: 'var(--space-6)' }}>
        <h2 id="reviews-title">{t('provider.reviewsTitle')}</h2>
        <ProviderReviews providerId={p.providerId} providerName={p.displayName} />
      </section>
    </>
  )
}
