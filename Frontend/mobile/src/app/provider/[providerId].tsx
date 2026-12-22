import { useQuery } from '@tanstack/react-query'
import { useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { catalogApi } from '../../api/catalog'
import { chooseProvider } from '../../booking/choose'
import { bookingDraft } from '../../booking/draft'
import { rateText } from '../../catalog/price'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Avatar, Badges, Rating } from '../../components/ProviderBits'
import { ProviderReviews } from '../../components/ReviewParts'
import { Screen } from '../../components/Screen'
import { ErrorState, LoadingState } from '../../components/States'
import { localDigits } from '../../i18n'
import { addDays, formatDayTime, formatMonthYear, formatNumber, nepalDateOf } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'
import { color, space } from '../../theme'

/**
 * C-07 Provider public profile: labels with what was checked, rating, jobs, about, services and rates, areas served
 * and, when opened from results, the next free times and "Select". Never phone, full name or address (FR-WRK-011).
 */
export default function ProviderScreen() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const { providerId, booking } = useLocalSearchParams<{ providerId: string; booking?: string }>()
  const draft = booking ? bookingDraft.get() : null
  const [allAreas, setAllAreas] = useState(false)

  const profile = useQuery({ queryKey: ['provider', providerId, lang], queryFn: () => catalogApi.provider(providerId) })
  const from = draft ? nepalDateOf(draft.slotStartUtc) : undefined
  const free = useQuery({
    queryKey: ['provider-free', providerId, draft?.serviceId, draft?.wardId, from, draft?.quantity],
    queryFn: () => catalogApi.freeSlots(providerId, draft!.serviceId, draft!.wardId, from!, addDays(from!, 13), draft!.quantity),
    enabled: !!draft,
  })

  if (profile.isPending) return <Screen back><LoadingState /></Screen>
  if (profile.isError) return <Screen back><ErrorState error={profile.error} onRetry={() => void profile.refetch()} /></Screen>
  const p = profile.data
  const areas = allAreas ? p.areas : p.areas.slice(0, 5)

  return (
    <Screen back onRefresh={() => void profile.refetch()} refreshing={profile.isRefetching}
      footer={draft && p.isBookable ? (
        <Button label={t('provider.select', { name: p.displayName })} disabled={!online}
          onPress={() => chooseProvider(p.providerId)} testID="select-provider" />
      ) : undefined}>
      <View style={styles.top}>
        <Avatar name={p.displayName} photo={p.photo} size={72} />
        <View style={{ flex: 1, gap: 2 }}>
          <AppText variant="h1">{p.displayName}</AppText>
          <AppText variant="small" tone="muted">
            {t(`providers.${p.type === 'Company' ? 'company' : 'individual'}`)}
            {p.memberSince ? ` · ${t('provider.memberSince', { date: formatMonthYear(p.memberSince, lang) })}` : ''}
          </AppText>
        </View>
      </View>
      {!p.isBookable && <AppText tone="warning">{t('provider.notTakingBookings')}</AppText>}
      <View style={styles.meta}>
        <Rating average={p.ratingAverage} count={p.ratingCount} isNew={p.isNew} />
        <AppText variant="small" tone="muted">{t('provider.jobs', { count: p.completedJobCount, n: formatNumber(p.completedJobCount, lang) })}</AppText>
      </View>
      <Badges explain badges={p.badges} />
      {p.bio && <AppText>{p.bio}</AppText>}

      {draft && (
        <Card>
          <AppText variant="h2">{t('provider.nextAvailable')}</AppText>
          {free.isPending ? <LoadingState />
            : free.isError ? <ErrorState error={free.error} onRetry={() => void free.refetch()} />
            : free.data.items.length === 0 ? <AppText tone="muted">{t('provider.noFreeSlots')}</AppText>
            : free.data.items.map((s) => <AppText key={s.slotStartUtc}>• {formatDayTime(s.slotStartUtc, lang)}</AppText>)}
        </Card>
      )}

      <Card>
        <AppText variant="h2">{t('provider.services')}</AppText>
        {p.services.length === 0 ? <AppText tone="muted">{t('provider.noServices')}</AppText> : p.services.map((s) => (
          <View key={s.serviceId} style={styles.row}>
            <View style={{ flex: 1 }}>
              <AppText>{s.name}</AppText>
              <AppText variant="small" tone="muted">{s.categoryName}</AppText>
            </View>
            <View style={{ alignItems: 'flex-end' }}>
              <AppText variant="bodyStrong" tone="primary">
                {s.rate === null ? t('price.byQuote') : rateText(t, s.rate, s.priceBasis, s.unitName, lang)}
              </AppText>
              {s.priceBasis === 'PerHour' && s.minHours ? (
                <AppText variant="small" tone="muted">{t('provider.minHours', { n: formatNumber(s.minHours, lang) })}</AppText>
              ) : null}
            </View>
          </View>
        ))}
      </Card>

      <Card>
        <AppText variant="h2">{t('provider.areas')}</AppText>
        {areas.map((a) => (
          <View key={a.municipalityId} style={styles.row}>
            <AppText style={{ flex: 1 }}>{a.municipalityName}</AppText>
            <AppText variant="small" tone="muted">{t('provider.wards', { list: a.wardNos.map((w) => localDigits(w, lang)).join(', ') })}</AppText>
          </View>
        ))}
        {p.areas.length > 5 && !allAreas && <Button variant="secondary" label={t('provider.showAll')} onPress={() => setAllAreas(true)} />}
      </Card>

      <Card>
        <AppText variant="h2">{t('provider.reviewsTitle')}</AppText>
        <ProviderReviews providerId={p.providerId} providerName={p.displayName} />
      </Card>
    </Screen>
  )
}

const styles = StyleSheet.create({
  top: { flexDirection: 'row', alignItems: 'center', gap: space[3] },
  meta: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: space[3] },
  row: { flexDirection: 'row', gap: space[3], paddingVertical: space[2], borderTopWidth: 1, borderTopColor: color.border },
})
