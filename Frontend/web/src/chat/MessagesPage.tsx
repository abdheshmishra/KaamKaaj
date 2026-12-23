import { useInfiniteQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { chatApi, chatKey, chatPath, type ChatSide, type ChatThread } from '../api/chat'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDay } from '../format/dates'
import { formatTime, nepalDateOf } from '../format/format'
import styles from './Chat.module.css'

/** C-29 messages list (and the provider twin): booking chats, newest activity first, 20 at a time. */
export function MessagesPage({ side }: { side: ChatSide }) {
  const { t } = useTranslation()
  const [today] = useState(() => nepalDateOf(new Date().toISOString()))
  const threads = useInfiniteQuery({
    queryKey: chatKey.threads(side),
    queryFn: ({ pageParam }) => chatApi.threads(side, pageParam),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
  })

  if (threads.isPending) return <LoadingState />
  if (threads.isError) return <ErrorState error={threads.error} onRetry={() => void threads.refetch()} />
  const items = threads.data.pages.flatMap((p) => p.items)

  return (
    <>
      <h1>{t('chat.listTitle')}</h1>
      {items.length === 0
        ? <EmptyState message={t(side === 'customer' ? 'chat.listEmpty' : 'chat.listEmptyProvider')}
            action={side === 'customer' ? <Link className={buttonClass('secondary')} to="/">{t('chat.bookService')}</Link> : undefined} />
        : (
          <ul className={styles.list}>
            {items.map((thread) => <ThreadRow key={thread.bookingId} thread={thread} side={side} today={today} />)}
          </ul>
        )}
      {threads.hasNextPage && (
        <p><Button variant="secondary" onClick={() => void threads.fetchNextPage()} disabled={threads.isFetchingNextPage}>{t('chat.more')}</Button></p>
      )}
    </>
  )
}

function ThreadRow({ thread, side, today }: { thread: ChatThread; side: ChatSide; today: string }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const last = thread.lastMessage
  const sentDay = nepalDateOf(last.sentAtUtc)
  const when = sentDay === today ? formatTime(last.sentAtUtc, lang) : formatDay(sentDay, lang)
  const text = last.preview || (last.hasPhoto ? t('chat.photoPreview') : '')
  const name = thread.counterpart.displayName
  return (
    <li>
      <Link to={chatPath(side, thread.bookingId)} className={`${styles.row} ${thread.unreadCount > 0 ? styles.unreadRow : ''}`}
        aria-label={t('chat.rowLabel', { name, service: thread.service.name, count: thread.unreadCount })}>
        <span className={styles.avatar} aria-hidden="true">{(name || '?').slice(0, 1).toUpperCase()}</span>
        <span>
          <p className={styles.name}>{name} · <span className={styles.muted}>{thread.service.name} · {thread.bookingNumber}</span></p>
          <p className={styles.preview}>{last.fromMe ? `${t('chat.you')}: ` : ''}{text}</p>
        </span>
        <span className={styles.side}>
          <span className={styles.muted}>{when}</span>
          {thread.unreadCount > 0 && <span className={styles.count}>{thread.unreadCount > 9 ? '9+' : thread.unreadCount}</span>}
          {thread.chatState === 'ReadOnly' && <span className={styles.tag}>{t('chat.readOnlyTag')}</span>}
        </span>
      </Link>
    </li>
  )
}
