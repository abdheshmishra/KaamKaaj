import { useQuery } from '@tanstack/react-query'
import { useLocalSearchParams } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { catalogApi } from '../../api/catalog'
import { chooseProvider } from '../../booking/choose'
import { bookingDraft } from '../../booking/draft'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PublicProfileView } from '../../components/PublicProfileView'
import { ProviderReviews } from '../../components/ReviewParts'
import { Screen } from '../../components/Screen'
import { ErrorState, LoadingState } from '../../components/States'
import { addDays, formatDayTime, nepalDateOf } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'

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

  return (
    <Screen back onRefresh={() => void profile.refetch()} refreshing={profile.isRefetching}
      footer={draft && p.isBookable ? (
        <Button label={t('provider.select', { name: p.displayName })} disabled={!online}
          onPress={() => chooseProvider(p.providerId)} testID="select-provider" />
      ) : undefined}>
      <PublicProfileView p={p}>
        {draft && (
          <Card>
            <AppText variant="h2">{t('provider.nextAvailable')}</AppText>
            {free.isPending ? <LoadingState />
              : free.isError ? <ErrorState error={free.error} onRetry={() => void free.refetch()} />
              : free.data.items.length === 0 ? <AppText tone="muted">{t('provider.noFreeSlots')}</AppText>
              : free.data.items.map((s) => <AppText key={s.slotStartUtc}>• {formatDayTime(s.slotStartUtc, lang)}</AppText>)}
          </Card>
        )}
      </PublicProfileView>

      <Card>
        <AppText variant="h2">{t('provider.reviewsTitle')}</AppText>
        <ProviderReviews providerId={p.providerId} providerName={p.displayName} />
      </Card>
    </Screen>
  )
}
