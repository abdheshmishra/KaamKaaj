import { useInfiniteQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { chatApi, chatKey, chatPath, type ChatSide, type ChatThread } from '../api/chat'
import { AppText } from '../components/AppText'
import { LoadMore } from '../components/LoadMore'
import { Screen } from '../components/Screen'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDay, formatTime, nepalDateOf } from '../lib/format'
import { loadNext } from '../lib/pagedList'
import { useRefreshOnFocus } from '../lib/useRefreshOnFocus'
import { color, radius, space } from '../theme'

/** C-29 messages list (and the provider twin): booking chats, newest activity first, more load while scrolling. */
export function MessagesList({ side }: { side: ChatSide }) {
  const { t } = useTranslation()
  const [today] = useState(() => nepalDateOf(new Date().toISOString()))
  const threads = useInfiniteQuery({
    queryKey: chatKey.threads(side),
    queryFn: ({ pageParam }) => chatApi.threads(side, pageParam),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
  })
  useRefreshOnFocus(threads.refetch)
  const items = threads.data?.pages.flatMap((p) => p.items) ?? []

  return (
    <Screen title={t('chat.listTitle')} edges={['top']} onRefresh={() => void threads.refetch()}
      refreshing={threads.isRefetching && !threads.isFetchingNextPage} onEndReached={loadNext(threads)}>
      {threads.isPending ? <LoadingState />
        : threads.isError ? <ErrorState error={threads.error} onRetry={() => void threads.refetch()} />
          : items.length === 0 ? <EmptyState message={t(side === 'customer' ? 'chat.listEmpty' : 'chat.listEmptyProvider')} />
            : items.map((thread) => <Row key={thread.bookingId} thread={thread} side={side} today={today} />)}
      <LoadMore list={threads} label={t('chat.more')} />
    </Screen>
  )
}

function Row({ thread, side, today }: { thread: ChatThread; side: ChatSide; today: string }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const last = thread.lastMessage
  const day = nepalDateOf(last.sentAtUtc)
  const when = day === today ? formatTime(last.sentAtUtc, lang) : formatDay(day, lang)
  const name = thread.counterpart.displayName
  const unread = thread.unreadCount > 0
  const text = `${last.fromMe ? `${t('chat.you')}: ` : ''}${last.preview || (last.hasPhoto ? t('chat.photoPreview') : '')}`
  return (
    <Pressable accessibilityRole="button" testID={`thread-${thread.bookingId}`}
      accessibilityLabel={t('chat.rowLabel', { name, service: thread.service.name, count: thread.unreadCount })}
      onPress={() => router.push(chatPath(side, thread.bookingId) as never)}
      style={({ pressed }) => [styles.row, unread && styles.unread, pressed && styles.pressed]}>
      <View style={styles.avatar}><AppText variant="bodyStrong" tone="primary">{(name || '?').slice(0, 1).toUpperCase()}</AppText></View>
      <View style={styles.text}>
        <AppText variant="bodyStrong" numberOfLines={1}>{name}</AppText>
        <AppText variant="small" tone="muted" numberOfLines={1}>{thread.service.name} · {thread.bookingNumber}</AppText>
        <AppText tone={unread ? 'default' : 'muted'} variant={unread ? 'bodyStrong' : 'body'} numberOfLines={1}>{text}</AppText>
      </View>
      <View style={styles.side}>
        <AppText variant="small" tone="muted">{when}</AppText>
        {unread && <View style={styles.count}><AppText variant="small" style={styles.countText}>{thread.unreadCount > 9 ? '9+' : thread.unreadCount}</AppText></View>}
        {thread.chatState === 'ReadOnly' && <AppText variant="small" tone="muted">{t('chat.readOnlyTag')}</AppText>}
      </View>
    </Pressable>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', gap: space[3], alignItems: 'center', padding: space[4], borderRadius: radius.lg,
    backgroundColor: color.surface, borderWidth: 1, borderColor: color.border },
  unread: { borderColor: color.primary },
  pressed: { opacity: 0.85 },
  avatar: { width: 44, height: 44, borderRadius: 22, alignItems: 'center', justifyContent: 'center', backgroundColor: color.primarySubtle },
  text: { flex: 1, gap: 2 },
  side: { alignItems: 'flex-end', gap: space[1] },
  count: { minWidth: 22, height: 22, paddingHorizontal: 6, borderRadius: 11, backgroundColor: color.accent, alignItems: 'center', justifyContent: 'center' },
  countText: { color: '#1f1300', fontWeight: '700' },
})
