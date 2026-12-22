import { useInfiniteQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { casesApi } from '../../api/cases'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { Segments } from '../../components/Segments'
import { SignedInOnly } from '../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { CaseStatusChip } from '../../cases/caseParts'
import { categoryLabel } from '../../cases/categoryLabel'
import { formatDayTime } from '../../lib/format'
import { space } from '../../theme'

type Group = 'open' | 'closed'

export default function MyCasesScreen() {
  return <SignedInOnly><MyCases /></SignedInOnly>
}

/** C-24 list: Open · Closed, newest first, with "New case" (C-23). */
function MyCases() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [group, setGroup] = useState<Group>('open')
  const list = useInfiniteQuery({
    queryKey: ['cases', group, lang],
    queryFn: ({ pageParam }) => casesApi.list(group, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  const items = list.data?.pages.flatMap((p) => p.items) ?? []
  const newCase = () => router.push('/cases/new')
  return (
    <Screen back title={t('cases.myTitle')} onRefresh={() => void list.refetch()} refreshing={list.isRefetching}>
      <Button variant="secondary" label={t('cases.newCase')} onPress={newCase} testID="new-case" />
      <Segments label={t('cases.myTitle')} value={group} onChange={setGroup}
        options={(['open', 'closed'] as const).map((g) => ({ value: g, label: t(`cases.tab.${g}`) }))} />
      {list.isPending ? <LoadingState />
        : list.isError ? <ErrorState error={list.error} onRetry={() => void list.refetch()} />
          : items.length === 0 ? <EmptyState message={t(`cases.empty_${group}`)} action={{ label: t('cases.contactTitle'), onPress: newCase }} />
            : (
              <>
                {items.map((c) => (
                  <Pressable key={c.publicId} accessibilityRole="link" onPress={() => router.push(`/cases/${c.publicId}`)}>
                    <Card>
                      <View style={styles.top}>
                        <AppText variant="bodyStrong" style={{ flex: 1 }}>{c.caseNumber} · {t(`cases.type.${c.type}`)}</AppText>
                        <CaseStatusChip status={c.status} />
                      </View>
                      <AppText>{c.booking ? `${c.booking.bookingNumber} · ${c.booking.serviceName}` : t('cases.noBooking')}</AppText>
                      {c.category && <AppText>{categoryLabel(t, c.category)}</AppText>}
                      <AppText variant="small" tone="muted">
                        {c.side === 'AboutMe' ? `${t('cases.aboutYou')} · ` : ''}{t('cases.lastUpdate', { when: formatDayTime(c.lastUpdateAtUtc, lang) })}
                      </AppText>
                    </Card>
                  </Pressable>
                ))}
                {list.hasNextPage && (
                  <Button variant="secondary" label={t('providers.loadMore')} busy={list.isFetchingNextPage} onPress={() => void list.fetchNextPage()} />
                )}
              </>
            )}
    </Screen>
  )
}

const styles = StyleSheet.create({
  top: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
})
