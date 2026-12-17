import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { chooseProvider } from '../booking/draft'
import { useOnline } from '../components/useOnline'
import { catalogApi } from '../api/catalog'
import { Button } from '../components/Button'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDayTime } from '../format/dates'
import { addDays, nepalDateOf } from '../format/format'
import { ProviderReviews } from '../reviews/ProviderReviews'
import { PublicProfileView } from './PublicProfileView'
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

  return (
    <>
      {back && <Link className={styles.crumb} to={back}>{t('provider.backToResults')}</Link>}
      <PublicProfileView p={p} />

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
