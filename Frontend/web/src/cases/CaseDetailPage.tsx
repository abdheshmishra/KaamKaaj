import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useParams } from 'react-router'
import { casesApi, maxCasePhotos, openCaseStatuses, type CaseDetail } from '../api/cases'
import { Button } from '../components/Button'
import { Banner, TextArea } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { PhotoPicker } from '../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../components/photos'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import { CaseStatusChip } from './CaseParts'
import { categoryLabel } from './categoryLabel'
import styles from './Cases.module.css'

/**
 * C-24 case detail: the case, its booking, the messages both sides and support can read (the support team is never
 * named; internal notes never reach the app), its steps, and a reply box while the case is open. Outcomes appear
 * with the support tools (Phase 10).
 */
export function CaseDetailPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { caseId = '' } = useParams()
  const raised = (useLocation().state as { raised?: string } | null)?.raised
  const detail = useQuery({ queryKey: ['case', caseId, lang], queryFn: () => casesApi.get(caseId) })
  if (detail.isPending) return <LoadingState />
  if (detail.isError) return <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
  const c = detail.data
  const open = openCaseStatuses.includes(c.status)
  const otherSide = t(c.side === 'Raised' ? 'cases.author.provider' : 'cases.author.customer')

  return (
    <>
      <p><Link to="/account/cases">{t('cases.myTitle')}</Link></p>
      <h1>{t('cases.caseTitle', { number: c.caseNumber })}</h1>
      <p className={styles.top}>
        <span>{t(`cases.type.${c.type}`)}{c.category && <> · {categoryLabel(t, c.category)}</>}</span>
        <CaseStatusChip status={c.status} />
      </p>
      {raised && <Banner tone="success">{t('cases.raised', { number: raised })}</Banner>}
      {c.status === 'AwaitingInformation' && (
        <Banner tone="warning">
          {t('cases.needInfo')}
          {c.infoRequestDueAtUtc && <> {t('cases.needInfoBy', { when: formatDayTime(c.infoRequestDueAtUtc, lang) })}</>}
        </Banner>
      )}
      {!open && <Banner tone="info">{t(c.status === 'Resolved' ? 'cases.resolvedNote' : 'cases.rejectedNote')}</Banner>}
      {c.booking && (
        <p>{t('cases.booking')}: <Link to={`/bookings/${c.booking.publicId}`}>{c.booking.bookingNumber}</Link> · {c.booking.serviceName}</p>
      )}

      <section className={styles.card} aria-labelledby="messages-title">
        <h2 id="messages-title">{t('cases.messages')}</h2>
        <ul className={styles.messages}>
          {c.messages.map((m) => (
            <li key={m.messageId} className={`${styles.message} ${m.authorRole === 'You' ? styles.mine : ''}`}>
              <span className={styles.muted}>
                {m.authorRole === 'You' ? t('cases.author.you') : m.authorRole === 'SupportTeam' ? t('cases.author.support') : otherSide}
                {' · '}{formatDayTime(m.createdAtUtc, lang)}
              </span>
              {m.body && <p>{m.body}</p>}
              {m.photo && (
                <a href={m.photo.url} target="_blank" rel="noreferrer">
                  <img className={styles.photo} src={m.photo.url} alt={t('cases.photoAlt')} />
                </a>
              )}
            </li>
          ))}
        </ul>
        {open ? <Composer detail={c} /> : <p className={formStyles.helper}>{t('cases.closed')}</p>}
      </section>

      <section className={styles.card} aria-labelledby="steps-title">
        <h2 id="steps-title">{t('cases.steps')}</h2>
        <ol className={styles.steps}>
          {c.timeline.map((s) => (
            <li key={`${s.status}-${s.atUtc}`}>{t(`cases.status.${s.status}`)} · {formatDayTime(s.atUtc, lang)}</li>
          ))}
        </ol>
        <p className={formStyles.helper}>{t('cases.targets')}</p>
      </section>
    </>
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
  const idempotencyKey = useRef(crypto.randomUUID())
  const photosLeft = Math.max(0, Math.min(5, maxCasePhotos - detail.photoCount))

  const send = useMutation({
    mutationFn: () => casesApi.addMessage(detail.publicId,
      { ...(body.trim() ? { body: body.trim() } : {}), uploadIds: photos.map((p) => p.uploadId!) }, idempotencyKey.current),
    onSuccess: async () => {
      idempotencyKey.current = crypto.randomUUID()
      setBody('')
      setPhotos([])
      setProblem(null)
      await queryClient.invalidateQueries({ queryKey: ['case', detail.publicId] })
      void queryClient.invalidateQueries({ queryKey: ['cases'] })
    },
    onError: (error) => {
      idempotencyKey.current = crypto.randomUUID()
      setProblem(errorText(t, error))
      void queryClient.invalidateQueries({ queryKey: ['case', detail.publicId] })
    },
  })

  function submit() {
    const missing = !body.trim() && photos.length === 0 ? t('cases.writeSomething')
      : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) send.mutate()
  }

  return (
    <div className={formStyles.form}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <TextArea label={t('cases.reply')} maxLength={2000} value={body} onChange={(e) => setBody(e.target.value)} />
      {photosLeft > 0
        ? <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="CaseEvidence" max={photosLeft} />
        : <p className={formStyles.helper}>{t('cases.photoLimit')}</p>}
      <div className={formStyles.actions}>
        <Button onClick={submit} disabled={!online || send.isPending}>{send.isPending ? t('common.sending') : t('cases.sendReply')}</Button>
      </div>
      {!online && <p className={formStyles.helper}>{t('service.offline')}</p>}
    </div>
  )
}
