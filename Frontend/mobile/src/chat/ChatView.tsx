import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Image, Linking, Pressable, StyleSheet, View } from 'react-native'
import { chatApi, chatKey, type ChatMessage } from '../api/chat'
import { newIdempotencyKey } from '../api/client'
import { notificationsKey } from '../api/notifications'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { ChoiceList } from '../components/Choice'
import { PhotoPicker } from '../components/PhotoPicker'
import { Screen } from '../components/Screen'
import { ErrorState, LoadingState } from '../components/States'
import { TextField } from '../components/TextField'
import { errorText } from '../lib/errorText'
import { formatDay, formatTime, nepalDateOf } from '../lib/format'
import { photosReady, type PickedPhoto } from '../lib/photos'
import { useOnline } from '../lib/useOnline'
import { useWatchBooking } from '../realtime/useLive'
import { color, radius, space } from '../theme'

/** A message on its way: shown at once, then replaced by the saved one (or marked "Not sent" with Retry). */
interface Pending {
  clientMessageId: string
  body?: string
  uploadId?: string
  previewUri?: string
  failed?: string
}
type SetPending = (update: (all: Pending[]) => Pending[]) => void

/**
 * C-26 / P-13 booking chat (both apps). Newest at the bottom; new messages arrive live while the screen is open.
 * Sending is safe to retry (the same message id is never saved twice). Read-only after a cancellation and 7 days after
 * completion; nothing to send before the provider accepts.
 */
export function ChatView({ bookingId }: { bookingId: string }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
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
  const messages = useMemo(() => (chat.data?.pages.flatMap((p) => p.items) ?? []).slice().reverse(), [chat.data])
  const hasFromOthers = messages.some((m) => !m.fromMe)

  // Seen: move my read pointer to the newest message (once per new message).
  const marked = useRef<string | null>(null)
  useEffect(() => {
    const newest = messages.at(-1)
    if (!newest || !first || !hasFromOthers || newest.messageId === first.lastReadMessageId || marked.current === newest.messageId) return
    marked.current = newest.messageId
    chatApi.markRead(bookingId, newest.messageId).then(() => {
      void queryClient.invalidateQueries({ queryKey: ['chat-threads'] })
      void queryClient.invalidateQueries({ queryKey: notificationsKey.all })
    }).catch(() => { marked.current = null })
  }, [messages, first, hasFromOthers, bookingId, queryClient])

  if (chat.isPending) return <Screen back><LoadingState /></Screen>
  if (chat.isError) return <Screen back><ErrorState error={chat.error} onRetry={() => void chat.refetch()} /></Screen>
  const page = first!
  const name = page.counterpart.displayName
  const seenUpTo = page.readByOthersUpTo
  const lastMineSeen = seenUpTo ? messages.filter((m) => m.fromMe && m.messageId <= seenUpTo).at(-1)?.messageId : undefined

  const footer = page.chatState === 'Open'
    ? <Composer bookingId={bookingId} setPending={setPending} />
    : <Banner tone="info">{page.chatState === 'NotOpen' ? t('chat.notOpen', { name })
      : page.readOnlyFromUtc ? t('chat.closedOn', { date: formatDay(nepalDateOf(page.readOnlyFromUtc), lang) }) : t('chat.closed')}</Banner>

  return (
    <Screen back title={name || t('chat.title')} stickToBottom footer={footer}
      onRefresh={() => void chat.refetch()} refreshing={chat.isRefetching && !chat.isFetchingNextPage}>
      <AppText variant="small" tone="muted" style={{ marginTop: -space[3] }}>{page.bookingNumber}</AppText>
      <Banner tone="info">{t('chat.privacy')}</Banner>
      {chat.hasNextPage && (
        <Button variant="secondary" label={t('chat.older')} busy={chat.isFetchingNextPage} onPress={() => void chat.fetchNextPage()} testID="older" />
      )}
      {messages.length === 0 && pending.length === 0 && page.chatState === 'Open' && (
        <AppText tone="muted" style={styles.empty}>{t('chat.empty', { name })}</AppText>
      )}
      <View style={styles.thread} testID="chat-thread">
        {messages.map((m, index) => (
          <MessageRow key={m.messageId} message={m} lang={lang} bookingId={bookingId} seen={m.messageId === lastMineSeen}
            showDay={index === 0 || nepalDateOf(messages[index - 1].sentAtUtc) !== nepalDateOf(m.sentAtUtc)} />
        ))}
        {pending.map((p) => (
          <View key={p.clientMessageId} style={[styles.bubble, styles.mine, styles.pending]}>
            {p.previewUri && <Image source={{ uri: p.previewUri }} style={styles.photo} accessibilityIgnoresInvertColors />}
            {p.body && <AppText tone="onPrimary">{p.body}</AppText>}
            {p.failed
              ? <RetryRow bookingId={bookingId} item={p} setPending={setPending} />
              : <AppText variant="small" tone="onPrimary">{t('chat.sending')}</AppText>}
          </View>
        ))}
      </View>
    </Screen>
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
  const tone = m.fromMe ? 'onPrimary' : 'default'
  return (
    <>
      {showDay && (
        <View style={styles.day} importantForAccessibility="no-hide-descendants">
          <AppText variant="small" tone="muted">{formatDay(nepalDateOf(m.sentAtUtc), lang)}</AppText>
        </View>
      )}
      <View style={[styles.bubble, m.fromMe ? styles.mine : styles.theirs]} testID={`message-${m.messageId}`}>
        {m.photo && (
          <Pressable accessibilityRole="imagebutton" accessibilityLabel={t('chat.photoAlt')} onPress={() => void Linking.openURL(m.photo!.url)}>
            <Image source={{ uri: m.photo.url }} style={styles.photo} accessibilityIgnoresInvertColors />
          </Pressable>
        )}
        {m.body && <AppText tone={tone}>{m.body}</AppText>}
        <View style={styles.meta}>
          <AppText variant="small" tone={m.fromMe ? 'onPrimary' : 'muted'}>
            {formatTime(m.sentAtUtc, lang)}{seen ? ` · ${t('chat.seen')}` : ''}{m.reportedByMe ? ` · ${t('chat.reported')}` : ''}
          </AppText>
          {!m.fromMe && !m.reportedByMe && (
            <Pressable accessibilityRole="button" hitSlop={10} onPress={() => setReporting((r) => !r)} testID={`report-${m.messageId}`}>
              <AppText variant="small" tone="primary">{t('chat.report')}</AppText>
            </Pressable>
          )}
        </View>
        {reporting && <ReportForm messageId={m.messageId} bookingId={bookingId} onDone={() => setReporting(false)} />}
      </View>
    </>
  )
}

/** Reason → send. The message stays as it is and is kept for review; the other person isn't told who reported it. */
function ReportForm({ messageId, bookingId, onDone }: { messageId: string; bookingId: string; onDone: () => void }) {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const reasons = useQuery({ queryKey: chatKey.reasons, queryFn: chatApi.reasons, staleTime: 60 * 60_000 })
  const [reason, setReason] = useState<string | undefined>()
  const [note, setNote] = useState('')
  const key = useRef(newIdempotencyKey())
  const chosen = reasons.data?.find((r) => r.code === reason)
  const report = useMutation({
    mutationFn: () => chatApi.report(messageId, { reasonCode: reason!, ...(note.trim() ? { note: note.trim() } : {}) }, key.current),
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: chatKey.messages(bookingId) }); onDone() },
    onError: () => { key.current = newIdempotencyKey() },
  })

  if (reasons.isPending) return <LoadingState />
  if (reasons.isError) return <Banner tone="danger">{errorText(t, reasons.error)}</Banner>
  return (
    <View style={styles.report}>
      {report.isError && <Banner tone="danger">{errorText(t, report.error)}</Banner>}
      <ChoiceList label={t('chat.reportWhy')} value={reason} onChange={setReason} testID="report-reason"
        options={reasons.data.map((r) => ({ value: r.code, label: r.label }))} />
      {chosen?.requiresText && <TextField label={t('chat.reportNote')} maxLength={500} multiline value={note} onChangeText={setNote} testID="report-note" />}
      <AppText variant="small" tone="muted">{t('chat.reportKept')}</AppText>
      <Button label={t('chat.reportSend')} busy={report.isPending} testID="report-send"
        disabled={!reason || (chosen?.requiresText === true && !note.trim())} onPress={() => report.mutate()} />
      <Button variant="link" label={t('common.cancel')} onPress={onDone} />
    </View>
  )
}

function useSend(bookingId: string, setPending: SetPending) {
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

function RetryRow({ bookingId, item, setPending }: { bookingId: string; item: Pending; setPending: SetPending }) {
  const { t } = useTranslation()
  const send = useSend(bookingId, setPending)
  return (
    <View style={styles.meta}>
      <AppText variant="small" tone="onPrimary">{t('chat.failed')}</AppText>
      <Pressable accessibilityRole="button" accessibilityHint={item.failed} hitSlop={10} onPress={() => void send(item)} testID="retry">
        <AppText variant="small" tone="onPrimary" style={styles.underline}>{t('chat.retry')}</AppText>
      </Pressable>
    </View>
  )
}

/** Text and/or one photo, kept under the messages. Send waits for the photo upload. */
function Composer({ bookingId, setPending }: { bookingId: string; setPending: SetPending }) {
  const { t } = useTranslation()
  const online = useOnline()
  const send = useSend(bookingId, setPending)
  const [body, setBody] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const [withPhoto, setWithPhoto] = useState(false)

  function submit() {
    const missing = !body.trim() && photos.length === 0 ? t('chat.writeSomething') : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (missing) return
    const photo = photos[0]
    void send({ clientMessageId: newIdempotencyKey(), body: body.trim() || undefined, uploadId: photo?.uploadId, previewUri: photo?.uri })
    setBody('')
    setPhotos([])
    setWithPhoto(false)
  }

  return (
    <>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <TextField label={t('chat.message')} maxLength={2000} multiline compact value={body} onChangeText={setBody} testID="chat-input" />
      {withPhoto || photos.length > 0
        ? <PhotoPicker label={t('chat.photo')} photos={photos} onChange={setPhotos} purpose="ChatPhoto" max={1} />
        : <Button variant="link" label={t('chat.addPhoto')} onPress={() => setWithPhoto(true)} testID="chat-add-photo" />}
      <Button label={t('chat.send')} onPress={submit} disabled={!online} testID="chat-send" />
      {!online && <AppText variant="small" tone="muted">{t('chat.offline')}</AppText>}
    </>
  )
}

const styles = StyleSheet.create({
  thread: { gap: space[2] },
  empty: { textAlign: 'center', marginVertical: space[6] },
  day: { alignSelf: 'center', paddingHorizontal: space[3], paddingVertical: 2, borderRadius: radius.full,
    backgroundColor: color.surface, borderWidth: 1, borderColor: color.border, marginVertical: space[2] },
  bubble: { maxWidth: '82%', paddingHorizontal: space[3], paddingVertical: space[2], borderRadius: 18, gap: space[1] },
  theirs: { alignSelf: 'flex-start', backgroundColor: color.surface, borderBottomLeftRadius: 6, borderWidth: 1, borderColor: color.border },
  mine: { alignSelf: 'flex-end', backgroundColor: color.primary, borderBottomRightRadius: 6 },
  pending: { opacity: 0.75 },
  meta: { flexDirection: 'row', alignItems: 'center', gap: space[3], flexWrap: 'wrap' },
  photo: { width: 200, height: 150, borderRadius: 12 },
  report: { gap: space[2], padding: space[3], borderRadius: radius.md, backgroundColor: color.bg, marginTop: space[1] },
  underline: { textDecorationLine: 'underline' },
})
