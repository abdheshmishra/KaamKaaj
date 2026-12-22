import { useInfiniteQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { ChevronRight } from 'lucide-react-native'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { bookingsApi, type BookingGroup, type BookingStatus } from '../../api/bookings'
import { useSession } from '../../api/session'
import { AppText } from '../../components/AppText'
import { StatusChip } from '../../components/BookingParts'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { Segments } from '../../components/Segments'
import { SignInCard } from '../../components/SignInCard'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { formatDayTime, formatMoney } from '../../lib/format'
import { useRefreshOnFocus } from '../../lib/useRefreshOnFocus'
import { color, space } from '../../theme'

const groups: BookingGroup[] = ['upcoming', 'past', 'cancelled']
/** Statuses where the customer has something to do (C-25 "Action needed"). */
const needsCustomer: BookingStatus[] = ['QuotationPending', 'WorkSubmitted']

/** C-25 My bookings: Upcoming · Past · Cancelled, 20 at a time, and a link to quote requests. */
export default function Bookings() {
  const { t } = useTranslation()
  const status = useSession().status
  const [group, setGroup] = useState<BookingGroup>('upcoming')
  if (status === 'unknown') return <Screen title={t('bookings.title')}><LoadingState /></Screen>
  if (status === 'signedOut') {
    return <Screen title={t('bookings.title')}><SignInCard message={t('signIn.reason.bookings')} /></Screen>
  }
  return <BookingList group={group} setGroup={setGroup} />
}

function BookingList({ group, setGroup }: { group: BookingGroup; setGroup: (g: BookingGroup) => void }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const list = useInfiniteQuery({
    queryKey: ['bookings', group, lang],
    queryFn: ({ pageParam }) => bookingsApi.list(group, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  useRefreshOnFocus(list.refetch)
  const items = list.data?.pages.flatMap((p) => p.items) ?? []
  return (
    <Screen title={t('bookings.title')} onRefresh={() => void list.refetch()} refreshing={list.isRefetching}>
      <Segments label={t('bookings.title')} value={group} onChange={setGroup} testID="group"
        options={groups.map((g) => ({ value: g, label: t(`bookings.${g}`) }))} />
      <Button variant="link" label={t('requests.title')} onPress={() => router.push('/quotes')} testID="quote-requests" />
      {list.isPending ? <LoadingState />
        : list.isError ? <ErrorState error={list.error} onRetry={() => void list.refetch()} />
          : items.length === 0
            ? <EmptyState message={t(`bookings.empty_${group}`)}
                action={group === 'upcoming' ? { label: t('bookings.emptyAction'), onPress: () => router.navigate('/') } : undefined} />
            : (
              <>
                {items.map((b) => (
                  <Pressable key={b.publicId} accessibilityRole="link" onPress={() => router.push(`/booking/${b.publicId}`)}
                    testID={`booking-${b.bookingNumber}`}>
                    <Card style={styles.row}>
                      <View style={styles.main}>
                        <AppText variant="bodyStrong">{b.service.name}</AppText>
                        <AppText variant="small" tone="muted">{b.provider.displayName} · {formatDayTime(b.slotStartUtc, lang)}</AppText>
                        <View style={styles.tags}>
                          <StatusChip status={b.status} />
                          {(b.actionNeeded || needsCustomer.includes(b.status)) && (
                            <StatusChip tone="warning" label={t('bookings.actionNeeded')} />
                          )}
                        </View>
                      </View>
                      <View style={styles.side}>
                        {b.amount !== null && <AppText variant="bodyStrong">{formatMoney(b.amount, lang)}</AppText>}
                        <ChevronRight color={color.textMuted} size={20} />
                      </View>
                    </Card>
                  </Pressable>
                ))}
                {list.hasNextPage && (
                  <Button variant="secondary" label={t('providers.loadMore')} busy={list.isFetchingNextPage}
                    onPress={() => void list.fetchNextPage()} />
                )}
              </>
            )}
    </Screen>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: space[3] },
  main: { flex: 1, gap: space[1] },
  tags: { flexDirection: 'row', flexWrap: 'wrap', gap: space[2], marginTop: space[1] },
  side: { alignItems: 'flex-end', gap: space[1], flexDirection: 'row' },
})
