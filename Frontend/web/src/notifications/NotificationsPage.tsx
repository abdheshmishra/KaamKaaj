import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import type { TFunction } from 'i18next'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router'
import { notificationsApi, notificationsKey, type NotificationItem, type NotificationSide } from '../api/notifications'
import { Button } from '../components/Button'
import { Banner } from '../components/Form'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDayTime } from '../format/dates'
import { localDigits } from '../i18n'
import styles from './Notifications.module.css'

/**
 * C-27 Notifications list (customer side) and its provider-mode twin. Newest first, 20 at a time. Opening one marks
 * it read and goes to its page; texts stay in the language they were written in (FR-NOT-004).
 */
export function NotificationsPage({ side }: { side: NotificationSide }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const list = useInfiniteQuery({
    queryKey: notificationsKey.list(side),
    queryFn: ({ pageParam }) => notificationsApi.page(side, pageParam),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
  })
  const refresh = () => queryClient.invalidateQueries({ queryKey: notificationsKey.all })
  const readOne = useMutation({ mutationFn: notificationsApi.markRead, onSettled: refresh })
  const readAll = useMutation({
    mutationFn: (newestId: string) => notificationsApi.markAllRead(side, newestId),
    onSettled: refresh,
  })

  if (list.isError) return <ErrorState error={list.error} onRetry={() => void list.refetch()} />
  if (!list.data) return <LoadingState />
  const items = list.data.pages.flatMap((p) => p.items)
  const unread = list.data.pages[0].unreadCount
  const settings = side === 'provider' ? '/work/account/notifications' : '/account/notifications'

  function open(item: NotificationItem) {
    if (!item.readAtUtc) readOne.mutate(item.notificationId)
    void navigate(item.deepLink)
  }

  return (
    <>
      <div className={styles.head}>
        <h1>{t('notifications.title')}</h1>
        {unread > 0 && (
          <Button variant="secondary" disabled={readAll.isPending} onClick={() => readAll.mutate(items[0].notificationId)}>
            {t('notifications.markAll')}
          </Button>
        )}
      </div>
      <p className={styles.muted}><Link to={settings}>{t('notifications.settingsLink')}</Link></p>
      {readAll.isError && <Banner tone="danger">{errorText(t, readAll.error)}</Banner>}
      {items.length === 0 ? <EmptyState message={t('notifications.empty')} /> : (
        <ul className={styles.list}>
          {items.map((item) => <Row key={item.notificationId} item={item} onOpen={() => open(item)} />)}
        </ul>
      )}
      {list.hasNextPage && (
        <div className={styles.more}>
          <Button variant="secondary" disabled={list.isFetchingNextPage} onClick={() => void list.fetchNextPage()}>
            {t('notifications.more')}
          </Button>
        </div>
      )}
    </>
  )
}

function Row({ item, onOpen }: { item: NotificationItem; onOpen: () => void }) {
  const { t, i18n } = useTranslation()
  const unread = !item.readAtUtc
  return (
    <li>
      <button type="button" className={`${styles.row} ${unread ? styles.unread : ''}`} onClick={onOpen}>
        <span className={styles.icon} aria-hidden="true"><TypeIcon type={item.type} /></span>
        <span>
          <p className={styles.title}>{item.title}</p>
          <p className={styles.body}>{item.body}</p>
        </span>
        <span className={styles.time}>
          {when(item.createdAtUtc, i18n.language, t)}
          {unread && <span className={styles.dot} title={t('notifications.unread')} />}
          {unread && <span className="visually-hidden">{t('notifications.unread')}</span>}
        </span>
      </button>
    </li>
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

/** A small picture for the kind of notification. */
function TypeIcon({ type }: { type: string }) {
  const stroke = { fill: 'none', stroke: 'currentColor', strokeWidth: 1.8, strokeLinecap: 'round', strokeLinejoin: 'round' } as const
  if (type.startsWith('quote') || type.startsWith('inspection-offer') || type.startsWith('extra-work')) {
    return <svg viewBox="0 0 24 24" width="20" height="20"><path {...stroke} d="M7 3h7l4 4v14H7z M14 3v4h4 M10 12h5 M10 16h5" /></svg>
  }
  if (type.startsWith('case')) {
    return <svg viewBox="0 0 24 24" width="20" height="20"><path {...stroke} d="M12 3l8 4v5c0 4.5-3.4 8-8 9-4.6-1-8-4.5-8-9V7z M12 8v5 M12 16h.01" /></svg>
  }
  if (type.startsWith('review')) {
    return <svg viewBox="0 0 24 24" width="20" height="20"><path {...stroke} d="M12 3.5l2.6 5.3 5.9.9-4.3 4.1 1 5.8L12 16.8l-5.2 2.8 1-5.8-4.3-4.1 5.9-.9z" /></svg>
  }
  if (type.startsWith('job-request')) {
    return <svg viewBox="0 0 24 24" width="20" height="20"><path {...stroke} d="M4 6h16v12H4z M4 7l8 6 8-6" /></svg>
  }
  return <svg viewBox="0 0 24 24" width="20" height="20"><path {...stroke} d="M4 6h16v14H4z M4 10h16 M8 3v5 M16 3v5 M8 14h3" /></svg>
}
