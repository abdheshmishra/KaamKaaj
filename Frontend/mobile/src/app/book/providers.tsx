import { useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { SlidersHorizontal } from 'lucide-react-native'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { catalogApi, type BadgeType, type ProviderCard, type ProviderType, type SearchSort } from '../../api/catalog'
import { chooseProvider } from '../../booking/choose'
import { bookingDraft } from '../../booking/draft'
import { rateText } from '../../catalog/price'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Checkbox } from '../../components/Checkbox'
import { Avatar, Badges, Rating } from '../../components/ProviderBits'
import { Screen } from '../../components/Screen'
import { SelectField } from '../../components/SelectField'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { localDigits } from '../../i18n'
import { formatDayTime, formatMoney, formatNumber, formatTime, nepalDateOf } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'
import { color, radius, space } from '../../theme'

const filterBadges: BadgeType[] = ['IdVerified', 'BusinessVerified', 'SkillChecked']

/**
 * C-06 Provider results (step 2 of 3) for the service, area and time in the booking draft. Sort and filters ask the
 * server again; "Load more" follows the cursor. "Select" keeps the provider and goes to review and send.
 */
export default function ProvidersScreen() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const draft = bookingDraft.get()
  const [sort, setSort] = useState<SearchSort>('Recommended')
  const [type, setType] = useState<ProviderType | ''>('')
  const [minRating, setMinRating] = useState('')
  const [badges, setBadges] = useState<BadgeType[]>([])
  const [showFilters, setShowFilters] = useState(false)

  const service = useQuery({
    queryKey: ['service', draft?.serviceId, lang], queryFn: () => catalogApi.service(draft!.serviceId), enabled: !!draft,
  })
  const query = draft && {
    serviceId: draft.serviceId, wardId: draft.wardId, slotStartUtc: draft.slotStartUtc, slotEndUtc: draft.slotEndUtc,
    quantity: draft.quantity, sort, type: type || undefined, minRating: minRating ? Number(minRating) : undefined,
    badges: badges.length ? badges : undefined,
  }
  const results = useInfiniteQuery({
    queryKey: ['provider-search', query, lang],
    queryFn: ({ pageParam }) => catalogApi.providers(query!, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
    enabled: !!query,
  })

  if (!draft) {
    return (
      <Screen back>
        <EmptyState message={t('providers.missingDetails')} action={{ label: t('nav.home'), onPress: () => router.replace('/') }} />
      </Screen>
    )
  }

  const filterCount = (type ? 1 : 0) + (minRating ? 1 : 0) + badges.length
  const clear = () => { setType(''); setMinRating(''); setBadges([]) }
  const items = results.data?.pages.flatMap((p) => p.items) ?? []
  const total = results.data?.pages[0]?.totalCount ?? 0
  const s = service.data

  return (
    <Screen back onRefresh={() => void results.refetch()} refreshing={results.isRefetching}>
      <AppText variant="small" tone="muted">{t('book.step', { n: localDigits(2, lang), total: localDigits(3, lang) })}</AppText>
      <AppText variant="h1">{t('providers.title')}</AppText>
      <Card style={styles.summary}>
        <AppText style={{ flex: 1 }}>
          {s?.name}
          {draft.quantity ? ` · ${formatNumber(draft.quantity, lang)} ${s?.priceBasis === 'PerHour' ? t('providers.hoursShort') : s?.unitName ?? ''}` : ''}
          {' · '}{formatDayTime(draft.slotStartUtc, lang)}
        </AppText>
        <Button variant="link" label={t('common.edit')} onPress={() => router.back()} />
      </Card>

      <View style={styles.controls}>
        <View style={{ flex: 1 }}>
          <SelectField label={t('providers.sort')} value={sort} onChange={(v) => setSort(v as SearchSort)} testID="sort"
            options={[{ value: 'Recommended', label: t('providers.sortRecommended') }, { value: 'Rating', label: t('providers.sortRating') },
              { value: 'Price', label: t('providers.sortPrice') }]} />
        </View>
        <Pressable accessibilityRole="button" accessibilityState={{ expanded: showFilters }} onPress={() => setShowFilters(!showFilters)}
          style={[styles.filterButton, filterCount > 0 && styles.filterOn]} testID="filters">
          <SlidersHorizontal color={color.primary} size={18} />
          <AppText variant="small" tone="primary" style={{ fontWeight: '600' }}>{t('providers.filters', { n: localDigits(filterCount, lang) })}</AppText>
        </Pressable>
      </View>
      {sort === 'Recommended' && <AppText variant="small" tone="muted">{t('providers.recommendedExplained')}</AppText>}

      {showFilters && (
        <Card>
          <SelectField label={t('providers.type')} value={type} onChange={(v) => setType(v as ProviderType | '')}
            options={[{ value: '', label: t('providers.any') }, { value: 'Individual', label: t('providers.individual') },
              { value: 'Company', label: t('providers.company') }]} />
          <SelectField label={t('providers.minRating')} value={minRating} onChange={setMinRating}
            options={[{ value: '', label: t('providers.any') }, { value: '3', label: t('providers.ratingAtLeast', { n: localDigits(3, lang) }) },
              { value: '4', label: t('providers.ratingAtLeast', { n: localDigits(4, lang) }) }]} />
          <AppText variant="small" style={{ fontWeight: '600' }}>{t('providers.labelsFilter')}</AppText>
          {filterBadges.map((b) => (
            <Checkbox key={b} label={t(`badge.${b}.name`)} checked={badges.includes(b)}
              onChange={(on) => setBadges(on ? [...badges, b] : badges.filter((x) => x !== b))} />
          ))}
          {filterCount > 0 && <Button variant="secondary" label={t('providers.clearFilters')} onPress={clear} />}
        </Card>
      )}

      {results.isPending ? <LoadingState />
        : results.isError ? <ErrorState error={results.error} onRetry={() => void results.refetch()} />
        : (
          <>
            <AppText accessibilityLiveRegion="polite">{t('providers.count', { count: total, n: localDigits(total, lang) })}</AppText>
            {items.length === 0 ? (
              filterCount > 0
                ? <EmptyState message={t('providers.noMatch')} action={{ label: t('providers.clearFilters'), onPress: clear }} />
                : <EmptyState message={t('providers.noneFree')} action={{ label: t('providers.tryAnotherTime'), onPress: () => router.back() }} />
            ) : items.map((p) => <ProviderResult key={p.providerId} provider={p} start={draft.slotStartUtc} />)}
            {results.hasNextPage && (
              <Button variant="secondary" busy={results.isFetchingNextPage} label={t('providers.loadMore')}
                onPress={() => void results.fetchNextPage()} />
            )}
          </>
        )}
    </Screen>
  )
}

function ProviderResult({ provider: p, start }: { provider: ProviderCard; start: string }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const differentDay = nepalDateOf(p.nextAvailableAtUtc) !== nepalDateOf(start)
  return (
    <Card>
      <Pressable accessibilityRole="link" onPress={() => router.push(`/provider/${p.providerId}?booking=1`)} style={styles.top}
        testID={`provider-${p.providerId}`}>
        <Avatar name={p.displayName} photo={p.photo} />
        <View style={{ flex: 1, gap: 2 }}>
          <AppText variant="bodyStrong" tone="primary">{p.displayName}</AppText>
          <AppText variant="small" tone="muted">
            {t(`providers.${p.type === 'Company' ? 'company' : 'individual'}`)} · {t('provider.jobs', { count: p.completedJobCount, n: formatNumber(p.completedJobCount, lang) })}
          </AppText>
          <Rating average={p.ratingAverage} count={p.ratingCount} isNew={p.isNew} />
        </View>
      </Pressable>
      <Badges badges={p.badges.map((badge) => ({ badge }))} />
      <AppText variant="bodyStrong">
        {rateText(t, p.rate, p.priceBasis, p.unitName, lang)}
        {p.estimatedTotal !== p.rate && ` · ${t('providers.about', { money: formatMoney(p.estimatedTotal, lang) })}`}
      </AppText>
      <AppText variant="small" tone={p.freeAtSlot ? 'success' : 'muted'}>
        {p.freeAtSlot ? t('providers.freeAt', { time: formatTime(start, lang) })
          : t('providers.nextFree', { when: differentDay ? formatDayTime(p.nextAvailableAtUtc, lang) : formatTime(p.nextAvailableAtUtc, lang) })}
      </AppText>
      {!online && <AppText variant="small" tone="muted">{t('providers.offlineNote')}</AppText>}
      {p.freeAtSlot && (
        <Button label={t('providers.select')} disabled={!online} onPress={() => chooseProvider(p.providerId)} testID="select-provider" />
      )}
    </Card>
  )
}

const styles = StyleSheet.create({
  summary: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  controls: { flexDirection: 'row', alignItems: 'flex-end', gap: space[2] },
  filterButton: { flexDirection: 'row', alignItems: 'center', gap: space[1], minHeight: 48, paddingHorizontal: space[3],
    borderRadius: radius.sm, borderWidth: 1, borderColor: color.borderStrong, backgroundColor: color.surface },
  filterOn: { borderColor: color.primary, backgroundColor: color.primarySubtle },
  top: { flexDirection: 'row', gap: space[3], alignItems: 'center' },
})
