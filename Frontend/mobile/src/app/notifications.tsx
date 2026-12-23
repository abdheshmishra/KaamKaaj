import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import { CalendarDays, FileText, Inbox, ShieldAlert, Star } from 'lucide-react-native'
import type { TFunction } from 'i18next'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { variant } from '../api/config'
import { notificationsApi, notificationsKey, type NotificationItem } from '../api/notifications'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { LoadMore } from '../components/LoadMore'
import { Screen } from '../components/Screen'
import { SignedInOnly } from '../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { localDigits } from '../i18n'
import { formatDayTime } from '../lib/format'
import { hrefFromWebPath } from '../lib/links'
import { loadNext } from '../lib/pagedList'
import { color, radius, space } from '../theme'

export default function NotificationsScreen() {
  return <SignedInOnly><Notifications /></SignedInOnly>
}

/**
 * C-27 Notifications (both apps; each shows its own side). Newest first, more load while scrolling. Tapping one marks
 * it read and opens its screen; texts stay in the language they were written in (FR-NOT-004).
 */
function Notifications() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const list = useInfiniteQuery({
    queryKey: notificationsKey.list(variant),
    queryFn: ({ pageParam }) => notificationsApi.page(variant, pageParam),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
  })
  const refresh = () => queryClient.invalidateQueries({ queryKey: notificationsKey.all })
  const readOne = useMutation({ mutationFn: notificationsApi.markRead, onSettled: refresh })
  const readAll = useMutation({ mutationFn: (newestId: string) => notificationsApi.markAllRead(variant, newestId), onSettled: refresh })
  const items = list.data?.pages.flatMap((p) => p.items) ?? []
  const unread = list.data?.pages[0].unreadCount ?? 0

  function open(item: NotificationItem) {
    if (!item.readAtUtc) readOne.mutate(item.notificationId)
    const href = hrefFromWebPath(item.deepLink)
    if (href) router.push(href as never)
  }

  return (
    <Screen back title={t('notifications.title')} onRefresh={() => void list.refetch()} refreshing={list.isRefetching}
      onEndReached={loadNext(list)}>
      {unread > 0 && (
        <Button variant="secondary" label={t('notifications.markAll')} disabled={readAll.isPending} testID="mark-all"
          onPress={() => readAll.mutate(items[0].notificationId)} />
      )}
      {readAll.isError && <Banner tone="danger">{t('errors.generic')}</Banner>}
      {list.isPending ? <LoadingState />
        : list.isError ? <ErrorState error={list.error} onRetry={() => void list.refetch()} />
          : items.length === 0 ? <EmptyState message={t('notifications.empty')} />
            : items.map((item) => <Row key={item.notificationId} item={item} onPress={() => open(item)} />)}
      <LoadMore list={list} label={t('notifications.more')} />
      <AppText variant="small" tone="muted">{t('notifications.appNote')}</AppText>
      <AppText variant="small" tone="muted">{t('notifications.smsNote')}</AppText>
    </Screen>
  )
}

function Row({ item, onPress }: { item: NotificationItem; onPress: () => void }) {
  const { t, i18n } = useTranslation()
  const unread = !item.readAtUtc
  const Icon = item.type.startsWith('quote') || item.type.startsWith('inspection-offer') || item.type.startsWith('extra-work') ? FileText
    : item.type.startsWith('case') ? ShieldAlert
      : item.type.startsWith('review') ? Star
        : item.type.startsWith('job-request') ? Inbox : CalendarDays
  return (
    <Pressable accessibilityRole="button" testID={`notification-${item.notificationId}`} onPress={onPress}
      accessibilityLabel={`${unread ? `${t('notifications.unread')}. ` : ''}${item.title}. ${item.body}`}
      style={({ pressed }) => [styles.row, unread && styles.unread, pressed && styles.pressed]}>
      <View style={[styles.icon, unread && styles.iconUnread]}><Icon color={color.primary} size={20} /></View>
      <View style={styles.text}>
        <AppText variant="bodyStrong">{item.title}</AppText>
        <AppText tone="muted">{item.body}</AppText>
        <AppText variant="small" tone="muted">{when(item.createdAtUtc, i18n.language, t)}</AppText>
      </View>
      {unread && <View style={styles.dot} />}
    </Pressable>
  )
}

/** "5 min ago" for the last day, otherwise the date and time (BS first in Nepali). */
function when(utcIso: string, language: string, t: TFunction): string {
  const minutes = Math.max(0, Math.round((Date.now() - Date.parse(utcIso)) / 60_000))
  if (minutes < 1) return t('notifications.justNow')
  if (minutes < 60) return localDigits(t('notifications.minutesAgo', { count: minutes }), language)
  if (minutes < 24 * 60) return localDigits(t('notifications.hoursAgo', { count: Math.floor(minutes / 60) }), language)
  return formatDayTime(utcIso, language)
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', gap: space[3], alignItems: 'flex-start', padding: space[4], borderRadius: radius.lg,
    backgroundColor: color.surface, borderWidth: 1, borderColor: color.border },
  unread: { backgroundColor: color.primarySubtle, borderColor: 'transparent' },
  pressed: { opacity: 0.85 },
  icon: { width: 40, height: 40, borderRadius: 12, alignItems: 'center', justifyContent: 'center', backgroundColor: color.bg },
  iconUnread: { backgroundColor: color.surface },
  text: { flex: 1, gap: 2 },
  dot: { width: 10, height: 10, borderRadius: 5, backgroundColor: color.accent, marginTop: 6 },
})
