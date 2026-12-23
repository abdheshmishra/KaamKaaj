import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'
import { chatApi, chatKey, type ChatMessage, type ChatSide } from '../api/chat'
import { notificationsKey } from '../api/notifications'
import { Button } from '../components/Button'
import { Banner, ChoiceGroup, TextArea } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { PhotoPicker } from '../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../components/photos'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDay } from '../format/dates'
import { formatTime, nepalDateOf } from '../format/format'
import { useWatchBooking } from '../realtime/useLive'
import styles from './Chat.module.css'

/** A message on its way: shown at once, then replaced by the saved one (or marked failed with Retry). */
interface Pending {
  clientMessageId: string
  body?: string
  uploadId?: string
  previewUrl?: string
  failed?: string
}

/**
 * C-26 / P-13 booking chat. Text and one photo per message; new messages arrive live while the page is open (the
 * booking is followed). Sending is safe to retry: the same message id is never saved twice. Read-only after a
 * cancellation and 7 days after completion; nothing to send before the provider accepts.
 */
export function ChatPage({ side }: { side: ChatSide }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const queryClient = useQueryClient()
  useWatchBooking(bookingId)
  const [pending, setPending] = useState<Pending[]>([])

  const chat = useInfiniteQuery({
    queryKey: chatKey.messages(bookingId),
    queryFn: ({ pageParam }) => chatApi.messages(bookingId, pageParam),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
  })
  const first = chat.data?.pages[0]
  // Oldest at the top, newest at the bottom.
  const messages = useMemo(() => (chat.data?.pages.flatMap((p) => p.items) ?? []).slice().reverse(), [chat.data])
  const newestFromOthers = useMemo(() => [...messages].reverse().find((m) => !m.fromMe), [messages])

  // Seen: tell the server the newest message from the other side (once per new message).
  const markedRef = useRef<string | null>(null)
  useEffect(() => {
    const newest = messages.at(-1)
    if (!newest || !first || newest.messageId === first.lastReadMessageId || markedRef.current === newest.messageId) return
    if (!newestFromOthers) return
    markedRef.current = newest.messageId
    void chatApi.markRead(bookingId, newest.messageId).then(() => {
      void queryClient.invalidateQueries({ queryKey: ['chat-threads'] })
      void queryClient.invalidateQueries({ queryKey: notificationsKey.all })
    }).catch(() => { markedRef.current = null })
  }, [messages, first, newestFromOthers, bookingId, queryClient])

  // Keep the newest message in view.
  const endRef = useRef<HTMLDivElement>(null)
  const count = messages.length + pending.length
  useEffect(() => { endRef.current?.scrollIntoView?.({ block: 'end' }) }, [count])

  if (chat.isPending) return <LoadingState />
  if (chat.isError) return <ErrorState error={chat.error} onRetry={() => void chat.refetch()} />
  const page = first!
  const name = page.counterpart.displayName
  const backTo = side === 'customer' ? `/bookings/${bookingId}` : `/work/jobs/${bookingId}`
  const seenUpTo = page.readByOthersUpTo
  const lastMineSeen = seenUpTo ? messages.filter((m) => m.fromMe).map((m) => m.messageId).filter((id) => id <= seenUpTo).at(-1) : undefined

  return (
    <div className={styles.page}>
      <p><Link to={backTo}>{t(side === 'customer' ? 'chat.backToBooking' : 'chat.backToJob', { number: page.bookingNumber })}</Link></p>
      <h1 className={styles.title}>{name || t('chat.title')}</h1>
      <p className={styles.muted}>{page.bookingNumber}</p>
      <Banner tone="info">{t('chat.privacy')}</Banner>

      <section className={styles.thread} aria-label={t('chat.title')} aria-live="polite">
        {chat.hasNextPage && (
          <div className={styles.older}>
            <Button variant="secondary" onClick={() => void chat.fetchNextPage()} disabled={chat.isFetchingNextPage}>
              {t('chat.older')}
            </Button>
          </div>
        )}
        {messages.length === 0 && pending.length === 0 && page.chatState === 'Open' && (
          <p className={styles.empty}>{t('chat.empty', { name })}</p>
        )}
        <ol className={styles.messages}>
          {messages.map((m, index) => (
            <MessageRow key={m.messageId} message={m} lang={lang} bookingId={bookingId}
              showDay={index === 0 || nepalDateOf(messages[index - 1].sentAtUtc) !== nepalDateOf(m.sentAtUtc)}
              seen={m.messageId === lastMineSeen} />
          ))}
          {pending.map((p) => (
            <li key={p.clientMessageId} className={`${styles.bubble} ${styles.mine} ${styles.pending}`}>
              {p.previewUrl && <img className={styles.photo} src={p.previewUrl} alt={t('chat.photoAlt')} />}
              {p.body && <p>{p.body}</p>}
              <span className={styles.meta}>
                {p.failed ? <>{t('chat.failed')} · <RetryButton bookingId={bookingId} item={p} setPending={setPending} /></> : t('chat.sending')}
              </span>
            </li>
          ))}
        </ol>
        <div ref={endRef} />
      </section>

      {page.chatState === 'Open' && <Composer bookingId={bookingId} setPending={setPending} />}
      {page.chatState === 'NotOpen' && <Banner tone="info">{t('chat.notOpen', { name })}</Banner>}
      {page.chatState === 'ReadOnly' && (
        <Banner tone="info">
          {page.readOnlyFromUtc
            ? t('chat.closedOn', { date: formatDay(nepalDateOf(page.readOnlyFromUtc), lang) })
            : t('chat.closed')}
        </Banner>
      )}
    </div>
  )
}

function MessageRow({ message: m, lang, bookingId, showDay, seen }: {
  message: ChatMessage
  lang: string
  bookingId: string
  showDay: boolean
  seen: boolean
}) {
  const { t } = useTranslation()
  const [reporting, setReporting] = useState(false)
  return (
    <>
      {showDay && <li className={styles.day} aria-hidden="true"><span>{formatDay(nepalDateOf(m.sentAtUtc), lang)}</span></li>}
      <li className={`${styles.bubble} ${m.fromMe ? styles.mine : styles.theirs}`}>
        {m.photo && (
          <a href={m.photo.url} target="_blank" rel="noreferrer">
            <img className={styles.photo} src={m.photo.url} alt={t('chat.photoAlt')} />
          </a>
        )}
        {m.body && <p>{m.body}</p>}
        <span className={styles.meta}>
          {formatTime(m.sentAtUtc, lang)}
          {seen && <> · {t('chat.seen')}</>}
          {!m.fromMe && (m.reportedByMe
            ? <> · {t('chat.reported')}</>
            : <> · <button type="button" className={styles.linkButton} onClick={() => setReporting((r) => !r)}>{t('chat.report')}</button></>)}
        </span>
        {reporting && <ReportForm messageId={m.messageId} bookingId={bookingId} onDone={() => setReporting(false)} />}
      </li>
    </>
  )
}

/** "Report message" → reason → send. Reported messages stay as they are and are kept for review. */
function ReportForm({ messageId, bookingId, onDone }: { messageId: string; bookingId: string; onDone: () => void }) {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const reasons = useQuery({ queryKey: chatKey.reasons, queryFn: chatApi.reasons, staleTime: 60 * 60_000 })
  const [reason, setReason] = useState('')
  const [note, setNote] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(crypto.randomUUID())
  const chosen = reasons.data?.find((r) => r.code === reason)
  const report = useMutation({
    mutationFn: () => chatApi.report(messageId, { reasonCode: reason, ...(note.trim() ? { note: note.trim() } : {}) }, key.current),
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: chatKey.messages(bookingId) }); onDone() },
    onError: (error) => { key.current = crypto.randomUUID(); setProblem(errorText(t, error)) },
  })

  if (reasons.isPending) return <p className={styles.muted}>{t('chat.loading')}</p>
  if (reasons.isError) return <Banner tone="danger">{errorText(t, reasons.error)}</Banner>
  return (
    <div className={styles.report}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <ChoiceGroup legend={t('chat.reportWhy')} name={`report-${messageId}`} value={reason} onChange={setReason}
        options={reasons.data.map((r) => ({ value: r.code, label: r.label }))} />
      {chosen?.requiresText && <TextArea label={t('chat.reportNote')} maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />}
      <p className={formStyles.helper}>{t('chat.reportKept')}</p>
      <div className={formStyles.actions}>
        <Button variant="secondary" onClick={onDone}>{t('common.cancel')}</Button>
        <Button onClick={() => report.mutate()} disabled={!reason || (chosen?.requiresText && !note.trim()) || report.isPending}>
          {t('chat.reportSend')}
        </Button>
      </div>
    </div>
  )
}

function useSend(bookingId: string, setPending: (update: (all: Pending[]) => Pending[]) => void) {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  return async (item: Pending) => {
    setPending((all) => [...all.filter((p) => p.clientMessageId !== item.clientMessageId), { ...item, failed: undefined }])
    try {
      await chatApi.send(bookingId, {
        clientMessageId: item.clientMessageId,
        ...(item.body ? { body: item.body } : {}),
        ...(item.uploadId ? { uploadId: item.uploadId } : {}),
      })
      await queryClient.invalidateQueries({ queryKey: chatKey.messages(bookingId) })
      setPending((all) => all.filter((p) => p.clientMessageId !== item.clientMessageId))
      void queryClient.invalidateQueries({ queryKey: ['chat-threads'] })
    } catch (error) {
      setPending((all) => all.map((p) => (p.clientMessageId === item.clientMessageId ? { ...p, failed: errorText(t, error) } : p)))
      void queryClient.invalidateQueries({ queryKey: chatKey.messages(bookingId) })
    }
  }
}

function RetryButton({ bookingId, item, setPending }: {
  bookingId: string
  item: Pending
  setPending: (update: (all: Pending[]) => Pending[]) => void
}) {
  const { t } = useTranslation()
  const send = useSend(bookingId, setPending)
  return <button type="button" className={styles.linkButton} title={item.failed} onClick={() => void send(item)}>{t('chat.retry')}</button>
}

/** Text and/or one photo. The draft stays when offline; Send waits for the photo upload. */
function Composer({ bookingId, setPending }: { bookingId: string; setPending: (update: (all: Pending[]) => Pending[]) => void }) {
  const { t } = useTranslation()
  const online = useOnline()
  const send = useSend(bookingId, setPending)
  const [body, setBody] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)

  function submit() {
    const missing = !body.trim() && photos.length === 0 ? t('chat.writeSomething')
      : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (missing) return
    const photo = photos[0]
    void send({ clientMessageId: crypto.randomUUID(), body: body.trim() || undefined, uploadId: photo?.uploadId, previewUrl: photo?.previewUrl })
    setBody('')
    setPhotos([])
  }

  return (
    <div className={styles.composer}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <TextArea label={t('chat.message')} maxLength={2000} rows={2} value={body} onChange={(e) => setBody(e.target.value)}
        onKeyDown={(e) => { if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) { e.preventDefault(); if (online) submit() } }} />
      <PhotoPicker label={t('chat.photo')} photos={photos} onChange={setPhotos} purpose="ChatPhoto" max={1} />
      <div className={formStyles.actions}>
        <Button onClick={submit} disabled={!online}>{t('chat.send')}</Button>
      </div>
      {!online && <p className={formStyles.helper}>{t('chat.offline')}</p>}
    </div>
  )
}
