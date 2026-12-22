import { router } from 'expo-router'
import { ChevronRight } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import type { BookingStatus } from '../api/bookings'
import type { InboxJobRequest, ProviderJobItem } from '../api/work'
import { AppText } from '../components/AppText'
import { StatusChip, type Tone } from '../components/BookingParts'
import { Card } from '../components/Card'
import { ChoiceList } from '../components/Choice'
import { TextField } from '../components/TextField'
import { formatDayTime, formatMoney } from '../lib/format'
import { color, space } from '../theme'
import type { ReasonValue } from './reasons'

const providerTone: Partial<Record<BookingStatus, Tone>> = { WorkSubmitted: 'info' }

/** Booking status in the provider's words (the customer's words are `bookingStatus.*`). Never colour alone. */
export function JobStatusChip({ status }: { status: BookingStatus }) {
  const { t } = useTranslation()
  return <StatusChip status={status} tone={providerTone[status]} label={t(`jobStatus.${status}`)} />
}

/** One booking in a provider list (P-10); opens its detail. No address or phone in lists (API rule). */
export function JobCard({ job }: { job: ProviderJobItem }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  return (
    <Pressable accessibilityRole="link" onPress={() => router.push(`/work/job/${job.publicId}`)} testID={`job-${job.bookingNumber}`}>
      <Card style={styles.row}>
        <View style={styles.main}>
          <AppText variant="bodyStrong">{job.service.name}</AppText>
          <AppText variant="small" tone="muted">
            {job.bookingNumber} · {formatDayTime(job.slotStartUtc, lang)}
            {job.area ? ` · ${t('work.area', { municipality: job.area.municipality, ward: job.area.wardNo })}` : ''}
          </AppText>
          {job.customer && <AppText variant="small" tone="muted">{t('work.customer', { name: job.customer.firstName })}</AppText>}
          {job.member && <AppText variant="small" tone="muted">{t('work.member', { name: job.member.firstName })}</AppText>}
          {job.needsAction && <AppText variant="small" tone="warning">{t(`company.needsAction.${job.needsAction}`, { defaultValue: '' })}</AppText>}
          {job.status === 'Requested' && job.responseDueAtUtc && (
            <AppText variant="small" tone="warning">{t('work.answerBy', { time: formatDayTime(job.responseDueAtUtc, lang) })}</AppText>
          )}
          <View style={styles.tags}><JobStatusChip status={job.status} /></View>
        </View>
        <View style={styles.side}>
          {job.amount !== null && <AppText variant="bodyStrong">{formatMoney(job.amount, lang)}</AppText>}
          <ChevronRight color={color.textMuted} size={20} />
        </View>
      </Card>
    </Pressable>
  )
}

/** One open quote request in the inbox; opens it to answer (P-11). */
export function RequestCard({ request }: { request: InboxJobRequest }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  return (
    <Pressable accessibilityRole="link" onPress={() => router.push(`/work/request/${request.publicId}`)} testID={`request-${request.publicId}`}>
      <Card style={styles.row}>
        <View style={styles.main}>
          <AppText variant="bodyStrong">{request.service.name}</AppText>
          <AppText variant="small" tone="muted">
            {t('work.quoteRequest')}
            {request.area ? ` · ${t('work.area', { municipality: request.area.municipality, ward: request.area.wardNo })}` : ''}
          </AppText>
          {request.expiresAtUtc && <AppText variant="small" tone="warning">{t('work.openUntil', { time: formatDayTime(request.expiresAtUtc, lang) })}</AppText>}
          {request.budgetMax !== null && <AppText variant="small" tone="muted">{t('work.budget', { money: formatMoney(request.budgetMax, lang) })}</AppText>}
          <View style={styles.tags}>
            <StatusChip tone={request.myResponse === 'Pending' ? 'warning' : 'info'}
              label={t(`work.response.${request.myResponse}`, { defaultValue: request.myResponse })} />
          </View>
        </View>
        <ChevronRight color={color.textMuted} size={20} />
      </Card>
    </Pressable>
  )
}

/** A reason from a server list (labels `jobs.reason.*` / `jobs.cancelReason.*`) and a note; "Other" asks for the note. */
export function ReasonPicker({ list, codes, value, onChange, optional = false, errors, testID = 'reason' }: {
  list: 'reason' | 'cancelReason'
  codes: readonly string[]
  value: ReasonValue
  onChange: (next: ReasonValue) => void
  optional?: boolean
  errors: { code?: string; note?: string }
  testID?: string
}) {
  const { t } = useTranslation()
  return (
    <View style={{ gap: space[3] }}>
      <AppText variant="bodyStrong">{optional ? t('jobs.reasonOptional') : t('jobs.reasonLabel')}</AppText>
      <ChoiceList hideLabel label={optional ? t('jobs.reasonOptional') : t('jobs.reasonLabel')} value={value.code}
        onChange={(code) => onChange({ ...value, code })} testID={testID}
        options={codes.map((c) => ({ value: c, label: t(`jobs.${list}.${c}`) }))} />
      {errors.code && <AppText variant="small" tone="danger" accessibilityRole="alert">{errors.code}</AppText>}
      <TextField label={value.code === 'other' && !optional ? t('jobs.noteRequired') : t('jobs.noteOptional')} multiline maxLength={500}
        value={value.note} error={errors.note} onChangeText={(note) => onChange({ ...value, note })} testID={`${testID}-note`} />
    </View>
  )
}

/** The member's ID check as a chip (FR-COM-005). The documents themselves are never shown to the company. */
export function IdCheckChip({ status }: { status: string }) {
  const { t } = useTranslation()
  const tone: Tone = status === 'Approved' ? 'success' : status === 'Rejected' ? 'danger'
    : status === 'ChangesRequested' || status === 'NotStarted' || status === 'Draft' ? 'warning' : 'info'
  return <StatusChip tone={tone} label={t(`company.idCheck.${status}`, { defaultValue: status })} />
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: space[3] },
  main: { flex: 1, gap: space[1] },
  tags: { flexDirection: 'row', flexWrap: 'wrap', gap: space[2], marginTop: space[1] },
  side: { alignItems: 'center', gap: space[1], flexDirection: 'row' },
})
