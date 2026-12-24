import { useInfiniteQuery } from '@tanstack/react-query'
import { useState } from 'react'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip } from '../components/Chip'
import { dateTime } from '../components/format'
import { ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { roleLabels } from './labels'

/**
 * The booking chat, read-only. It loads only when the staff member chooses to open it, because every read is logged
 * (the server's access notice is shown above the messages).
 */
export function ChatReader({ caseId, load }: { caseId: string; load: (cursor?: string) => Promise<Schemas['CaseChat']> }) {
  const [open, setOpen] = useState(false)
  const chat = useInfiniteQuery({
    queryKey: ['case-chat', caseId],
    queryFn: ({ pageParam }) => load(pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
    enabled: open,
    gcTime: 0,
  })

  if (!open) {
    return (
      <div>
        <p className="muted">Reading the chat between the customer and the provider is logged.</p>
        <Button variant="secondary" onClick={() => setOpen(true)}>Open chat</Button>
      </div>
    )
  }
  if (chat.isLoading) return <LoadingState rows={4} label="Loading chat" />
  if (chat.error) return <ErrorState error={chat.error} onRetry={() => chat.refetch()} />
  const pages = chat.data?.pages ?? []
  const messages = pages.flatMap((p) => p.items ?? [])
  return (
    <div>
      {pages[0]?.accessNotice && <p className={styles.notice}>{pages[0].accessNotice}</p>}
      {messages.length === 0 ? <p className="muted">No messages in this chat.</p> : (
        <div className={styles.chat}>
          {messages.map((m) => (
            <div key={m.messageId} className={`${styles.bubble} ${m.senderRole === 'Provider' ? styles.right : ''}`}>
              <small>{m.senderName ?? roleLabels[m.senderRole ?? ''] ?? m.senderRole} · {roleLabels[m.senderRole ?? ''] ?? m.senderRole} · {dateTime(m.sentAtUtc)}
                {m.reported && <> <Chip tone="danger">Reported</Chip></>}</small>
              {m.body ?? (m.fileId ? <em className="muted">Photo</em> : null)}
            </div>
          ))}
        </div>
      )}
      {chat.hasNextPage && <Button small variant="ghost" busy={chat.isFetchingNextPage} onClick={() => chat.fetchNextPage()}>Load later messages</Button>}
    </div>
  )
}
