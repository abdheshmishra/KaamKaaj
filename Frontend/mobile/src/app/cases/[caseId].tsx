import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useFocusEffect, useLocalSearchParams } from 'expo-router'
import { useCallback, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Image, Linking, Pressable, StyleSheet, View } from 'react-native'
import { casesApi, maxCasePhotos, openCaseStatuses, type CaseDetail } from '../../api/cases'
import { newIdempotencyKey } from '../../api/client'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { PhotoPicker } from '../../components/PhotoPicker'
import { Screen } from '../../components/Screen'
import { Section } from '../../components/Section'
import { SignedInOnly } from '../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../components/States'
import { TextField } from '../../components/TextField'
import { CaseStatusChip } from '../../cases/caseParts'
import { categoryLabel } from '../../cases/categoryLabel'
import { errorText } from '../../lib/errorText'
import { caseFlashKey, flash } from '../../lib/flash'
import { formatDayTime } from '../../lib/format'
import { photosReady, type PickedPhoto } from '../../lib/photos'
import { useOnline } from '../../lib/useOnline'
import { color, radius, space } from '../../theme'

export default function CaseScreen() {
  return <SignedInOnly><Case /></SignedInOnly>
}

/**
 * C-24 case detail: the case, its booking, the messages both sides and support can read (the support team is never
 * named; internal notes never reach the app), its steps, and a reply box while the case is open.
 */
function Case() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { caseId } = useLocalSearchParams<{ caseId: string }>()
  const [raised, setRaised] = useState<string | undefined>()
  useFocusEffect(useCallback(() => {
    const number = flash.take<string>(caseFlashKey(caseId))
    if (number) setRaised(number)
  }, [caseId]))
  const detail = useQuery({ queryKey: ['case', caseId, lang], queryFn: () => casesApi.get(caseId) })
  if (detail.isPending) return <Screen back><LoadingState /></Screen>
  if (detail.isError) return <Screen back><ErrorState error={detail.error} onRetry={() => void detail.refetch()} /></Screen>
  const c = detail.data
  const open = openCaseStatuses.includes(c.status)
  const otherSide = t(c.side === 'Raised' ? 'cases.author.provider' : 'cases.author.customer')

  return (
    <Screen back title={t('cases.caseTitle', { number: c.caseNumber })} onRefresh={() => void detail.refetch()} refreshing={detail.isRefetching}>
      <View style={styles.top}>
        <AppText style={{ flex: 1 }}>{t(`cases.type.${c.type}`)}{c.category ? ` · ${categoryLabel(t, c.category)}` : ''}</AppText>
        <CaseStatusChip status={c.status} />
      </View>
      {raised && <Banner tone="success">{t('cases.raised', { number: raised })}</Banner>}
      {c.status === 'AwaitingInformation' && (
        <Banner tone="warning">{`${t('cases.needInfo')}${c.infoRequestDueAtUtc ? ` ${t('cases.needInfoBy', { when: formatDayTime(c.infoRequestDueAtUtc, lang) })}` : ''}`}</Banner>
      )}
      {!open && <Banner tone="info">{t(c.status === 'Resolved' ? 'cases.resolvedNote' : 'cases.rejectedNote')}</Banner>}
      {c.booking && (
        <Button variant="link" label={`${t('cases.booking')}: ${c.booking.bookingNumber} · ${c.booking.serviceName}`}
          onPress={() => router.push(`/booking/${c.booking!.publicId}`)} />
      )}

      <Section title={t('cases.messages')}>
        {c.messages.map((m) => (
          <View key={m.messageId} style={[styles.message, m.authorRole === 'You' && styles.mine]}>
            <AppText variant="small" tone="muted">
              {m.authorRole === 'You' ? t('cases.author.you') : m.authorRole === 'SupportTeam' ? t('cases.author.support') : otherSide}
              {' · '}{formatDayTime(m.createdAtUtc, lang)}
            </AppText>
            {m.body && <AppText>{m.body}</AppText>}
            {m.photo && (
              <Pressable accessibilityRole="imagebutton" accessibilityLabel={t('cases.photoAlt')} onPress={() => void Linking.openURL(m.photo!.url)}>
                <Image source={{ uri: m.photo.url }} style={styles.photo} accessibilityIgnoresInvertColors />
              </Pressable>
            )}
          </View>
        ))}
        {open ? <Composer detail={c} /> : <AppText variant="small" tone="muted">{t('cases.closed')}</AppText>}
      </Section>

      <Section title={t('cases.steps')}>
        {c.timeline.map((s) => (
          <AppText key={`${s.status}-${s.atUtc}`}>{t(`cases.status.${s.status}`)} · {formatDayTime(s.atUtc, lang)}</AppText>
        ))}
        <AppText variant="small" tone="muted">{t('cases.targets')}</AppText>
      </Section>
    </Screen>
  )
}

/** Text, photos or both. Photos count toward the case's limit of 20 (5 at a time). */
function Composer({ detail }: { detail: CaseDetail }) {
  const { t } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [body, setBody] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(newIdempotencyKey())
  const photosLeft = Math.max(0, Math.min(5, maxCasePhotos - detail.photoCount))

  const send = useMutation({
    mutationFn: () => casesApi.addMessage(detail.publicId,
      { ...(body.trim() ? { body: body.trim() } : {}), uploadIds: photos.map((p) => p.uploadId!) }, idempotencyKey.current),
    onSuccess: async () => {
      idempotencyKey.current = newIdempotencyKey()
      setBody('')
      setPhotos([])
      setProblem(null)
      await queryClient.invalidateQueries({ queryKey: ['case', detail.publicId] })
      void queryClient.invalidateQueries({ queryKey: ['cases'] })
    },
    onError: (error) => {
      idempotencyKey.current = newIdempotencyKey()
      setProblem(errorText(t, error))
      void queryClient.invalidateQueries({ queryKey: ['case', detail.publicId] })
    },
  })

  function submit() {
    const missing = !body.trim() && photos.length === 0 ? t('cases.writeSomething') : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) send.mutate()
  }

  return (
    <View style={{ gap: space[3], marginTop: space[2] }}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <TextField label={t('cases.reply')} maxLength={2000} multiline value={body} onChangeText={setBody} testID="reply" />
      {photosLeft > 0
        ? <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="CaseEvidence" max={photosLeft} />
        : <AppText variant="small" tone="muted">{t('cases.photoLimit')}</AppText>}
      <Button label={send.isPending ? t('common.sending') : t('cases.sendReply')} onPress={submit} disabled={!online}
        busy={send.isPending} testID="send-reply" />
      {!online && <AppText variant="small" tone="muted">{t('service.offline')}</AppText>}
    </View>
  )
}

const styles = StyleSheet.create({
  top: { flexDirection: 'row', alignItems: 'center', gap: space[2], marginTop: -space[2] },
  message: { gap: 2, padding: space[3], borderRadius: radius.md, backgroundColor: color.bg, marginRight: space[8] },
  mine: { backgroundColor: color.primarySubtle, marginRight: 0, marginLeft: space[8] },
  photo: { width: 160, height: 120, borderRadius: radius.sm, marginTop: space[1] },
})
