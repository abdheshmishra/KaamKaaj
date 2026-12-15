import { useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { catalogApi, type BadgeType, type ProviderCard, type ProviderSearchQuery, type ProviderType, type SearchSort } from '../api/catalog'
import { rateText } from '../catalog/price'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { Checkbox, SelectField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import { formatMoney, formatNumber, formatTime, nepalDateOf } from '../format/format'
import { localDigits } from '../i18n'
import { Badges, Rating } from '../providers/ProviderBits'
import providerStyles from '../providers/Providers.module.css'
import styles from './Booking.module.css'
import { chooseProvider } from './draft'

const filterBadges: BadgeType[] = ['IdVerified', 'BusinessVerified', 'SkillChecked']

/**
 * C-06 Provider results for a service, ward and slot (from C-05). Sort and filters re-ask the server; "Load more"
 * follows the cursor. "Select" keeps the provider in the booking draft and goes to review and send (C-08).
 */
export function ProvidersPage() {
  const { t, i18n } = useTranslation()
  const { serviceId = '' } = useParams()
  const [params] = useSearchParams()
  const wardId = Number(params.get('wardId'))
  const start = params.get('start') ?? ''
  const end = params.get('end') ?? ''
  const quantity = params.get('quantity') ? Number(params.get('quantity')) : undefined

  const [sort, setSort] = useState<SearchSort>('Recommended')
  const [type, setType] = useState<ProviderType | ''>('')
  const [minRating, setMinRating] = useState('')
  const [badges, setBadges] = useState<BadgeType[]>([])
  const countRef = useRef<HTMLParagraphElement>(null)

  const service = useQuery({ queryKey: ['service', serviceId, i18n.language], queryFn: () => catalogApi.service(serviceId) })
  const query: ProviderSearchQuery = {
    serviceId, wardId, slotStartUtc: start, slotEndUtc: end, quantity, sort,
    type: type || undefined, minRating: minRating ? Number(minRating) : undefined, badges: badges.length ? badges : undefined,
  }
  const results = useInfiniteQuery({
    queryKey: ['provider-search', query, i18n.language],
    queryFn: ({ pageParam }) => catalogApi.providers(query, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
    enabled: Boolean(serviceId && wardId && start && end),
  })

  if (!wardId || !start || !end) {
    return <EmptyState message={t('providers.missingDetails')}
      action={<Link className={buttonClass()} to={`/services/${serviceId}/book`}>{t('providers.chooseDetails')}</Link>} />
  }

  const filterCount = (type ? 1 : 0) + (minRating ? 1 : 0) + badges.length
  const items = results.data?.pages.flatMap((p) => p.items) ?? []
  const total = results.data?.pages[0]?.totalCount ?? 0
  const context = new URLSearchParams({ service: serviceId, wardId: String(wardId), start, end })
  if (quantity) context.set('quantity', String(quantity))

  function changed() {
    requestAnimationFrame(() => countRef.current?.focus()) // Announce the new count (C-06).
  }

  return (
    <>
      <p className={styles.step}>{t('book.step', { n: localDigits(2, i18n.language), total: localDigits(3, i18n.language) })}</p>
      <h1>{t('providers.title')}</h1>
      <div className={styles.summary}>
        <span>
          {service.data?.name}
          {quantity ? ` · ${formatNumber(quantity, i18n.language)} ${service.data?.priceBasis === 'PerHour' ? t('providers.hoursShort') : service.data?.unitName ?? ''}` : ''}
          {' · '}{formatDayTime(start, i18n.language)}
        </span>
        <Link to={`/services/${serviceId}/book`}>{t('common.edit')}</Link>
      </div>

      <div className={styles.controls}>
        <SelectField label={t('providers.sort')} value={sort}
          onChange={(e) => { setSort(e.target.value as SearchSort); changed() }}>
          <option value="Recommended">{t('providers.sortRecommended')}</option>
          <option value="Rating">{t('providers.sortRating')}</option>
          <option value="Price">{t('providers.sortPrice')}</option>
        </SelectField>
      </div>
      {sort === 'Recommended' && <p className={formStyles.helper}>{t('providers.recommendedExplained')}</p>}

      <details className={styles.filters}>
        <summary>{t('providers.filters', { n: localDigits(filterCount, i18n.language) })}</summary>
        <div className={styles.filterBody}>
          <SelectField label={t('providers.type')} value={type}
            onChange={(e) => { setType(e.target.value as ProviderType | ''); changed() }}>
            <option value="">{t('providers.any')}</option>
            <option value="Individual">{t('providers.individual')}</option>
            <option value="Company">{t('providers.company')}</option>
          </SelectField>
          <SelectField label={t('providers.minRating')} value={minRating}
            onChange={(e) => { setMinRating(e.target.value); changed() }}>
            <option value="">{t('providers.any')}</option>
            <option value="3">{t('providers.ratingAtLeast', { n: localDigits(3, i18n.language) })}</option>
            <option value="4">{t('providers.ratingAtLeast', { n: localDigits(4, i18n.language) })}</option>
          </SelectField>
          <fieldset style={{ border: 0, padding: 0, margin: 0, display: 'grid', gap: 'var(--space-2)' }}>
            <legend className={formStyles.label}>{t('providers.labelsFilter')}</legend>
            {filterBadges.map((b) => (
              <Checkbox key={b} label={t(`badge.${b}.name`)} checked={badges.includes(b)}
                onChange={(e) => { setBadges(e.target.checked ? [...badges, b] : badges.filter((x) => x !== b)); changed() }} />
            ))}
          </fieldset>
          {filterCount > 0 && (
            <Button variant="secondary" onClick={() => { setType(''); setMinRating(''); setBadges([]); changed() }}>
              {t('providers.clearFilters')}
            </Button>
          )}
        </div>
      </details>

      {results.isPending ? <LoadingState /> : results.isError
        ? <ErrorState error={results.error} onRetry={() => void results.refetch()} />
        : (
          <>
            <p ref={countRef} tabIndex={-1} aria-live="polite">{t('providers.count', { count: total, n: localDigits(total, i18n.language) })}</p>
            {items.length === 0 ? (
              filterCount > 0
                ? <EmptyState message={t('providers.noMatch')}
                    action={<Button variant="secondary" onClick={() => { setType(''); setMinRating(''); setBadges([]) }}>{t('providers.clearFilters')}</Button>} />
                : <EmptyState message={t('providers.noneFree')}
                    action={<Link className={buttonClass()} to={`/services/${serviceId}/book`}>{t('providers.tryAnotherTime')}</Link>} />
            ) : (
              <ul className={providerStyles.list}>
                {items.map((p) => <ProviderResult key={p.providerId} provider={p} context={context.toString()} start={start} />)}
              </ul>
            )}
            {results.hasNextPage && (
              <Button variant="secondary" disabled={results.isFetchingNextPage} onClick={() => void results.fetchNextPage()}>
                {results.isFetchingNextPage ? t('state.loading') : t('providers.loadMore')}
              </Button>
            )}
          </>
        )}
    </>
  )
}

function ProviderResult({ provider: p, context, start }: { provider: ProviderCard; context: string; start: string }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const navigate = useNavigate()
  const differentDay = nepalDateOf(p.nextAvailableAtUtc) !== nepalDateOf(start)
  return (
    <li className={providerStyles.card}>
      <div className={providerStyles.top}>
        {p.photo ? <img className={providerStyles.avatar} src={p.photo.url} alt="" />
          : <span className={providerStyles.avatar} aria-hidden="true">{p.displayName.charAt(0)}</span>}
        <div>
          <p className={providerStyles.name}><Link to={`/providers/${p.providerId}?${context}`}>{p.displayName}</Link></p>
          <p className={providerStyles.meta}>
            <span>{t(`providers.${p.type === 'Company' ? 'company' : 'individual'}`)}</span>
            <Rating average={p.ratingAverage} count={p.ratingCount} isNew={p.isNew} />
            <span>{t('provider.jobs', { count: p.completedJobCount, n: formatNumber(p.completedJobCount, i18n.language) })}</span>
          </p>
        </div>
      </div>
      <Badges badges={p.badges.map((badge) => ({ badge }))} />
      <p className={providerStyles.price}>
        {rateText(t, p.rate, p.priceBasis, p.unitName, i18n.language)}
        {p.estimatedTotal !== p.rate && ` · ${t('providers.about', { money: formatMoney(p.estimatedTotal, i18n.language) })}`}
      </p>
      <p className={providerStyles.free}>
        {p.freeAtSlot ? t('providers.freeAt', { time: formatTime(start, i18n.language) })
          : t('providers.nextFree', { when: differentDay ? formatDayTime(p.nextAvailableAtUtc, i18n.language) : formatTime(p.nextAvailableAtUtc, i18n.language) })}
      </p>
      {!online && <p className={formStyles.helper}>{t('providers.offlineNote')}</p>}
      {p.freeAtSlot && (
        <Button disabled={!online} aria-label={t('providers.selectNamed', { name: p.displayName })}
          onClick={() => void navigate(chooseProvider(context, p.providerId))}>{t('providers.select')}</Button>
      )}
    </li>
  )
}
