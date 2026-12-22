import { useMutation, useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import * as Linking from 'expo-linking'
import { CheckCircle2, ChevronRight, CircleAlert, Circle } from 'lucide-react-native'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { applicationsApi, stepsFor, type Application } from '../../api/applications'
import { ApiError } from '../../api/client'
import { webBase } from '../../api/config'
import { ChangesBanner } from '../../apply/StepFrame'
import { WithApplication } from '../../apply/WithApplication'
import { applicationKey, isEditable, myApplicationsKey } from '../../apply/useApplication'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { StatusChip } from '../../components/BookingParts'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Checkbox } from '../../components/Checkbox'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Screen } from '../../components/Screen'
import { errorText } from '../../lib/errorText'
import { formatDayTime } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'
import { color, radius, space, touchTarget } from '../../theme'

const statusTone = {
  Draft: 'neutral', Submitted: 'info', UnderReview: 'info', ChangesRequested: 'warning', Approved: 'success', Rejected: 'danger',
} as const

/** P-08 Review and send, and P-09 status: one screen, by the application's status. */
export default function ApplicationReview() {
  return <WithApplication render={(versioned) => <ApplicationView app={versioned.data} />} />
}

function ApplicationView({ app }: { app: Application }) {
  const { t, i18n } = useTranslation()
  const steps = stepsFor(app.type)
  const editable = isEditable(app.status)
  const when = (iso: string | null) => (iso ? formatDayTime(iso, i18n.language) : '')
  const reason = [typeof app.decision?.reason === 'string' ? app.decision.reason : app.decision?.reason?.label, app.decision?.note]
    .filter(Boolean).join(' — ')

  return (
    <Screen back title={t(editable ? 'apply.review.title' : 'apply.status.title')}>
      <View style={styles.chipRow}>
        <StatusChip label={t(`apply.statusName.${app.status}`)} tone={statusTone[app.status]} />
        <AppText variant="small" tone="muted">{t(`apply.typeName.${app.type}`)}</AppText>
      </View>

      {app.status === 'ChangesRequested' && <ChangesBanner app={app} />}
      {(app.status === 'Submitted' || app.status === 'UnderReview') && (
        <Card style={{ gap: space[2] }}>
          <AppText variant="h2">{t('apply.status.checkingTitle')}</AppText>
          <AppText>{app.isReReview ? t('apply.status.reReview') : t('apply.status.checking')}</AppText>
          {app.submittedAtUtc ? <AppText variant="small" tone="muted">{t('apply.status.submittedAt', { time: when(app.submittedAtUtc) })}</AppText> : null}
        </Card>
      )}
      {app.status === 'Approved' && (
        <Card style={{ gap: space[2] }}>
          <AppText variant="h2">{t('apply.status.approvedTitle')}</AppText>
          <AppText>{t(app.type === 'Company' ? 'apply.status.approvedCompany' : 'apply.status.approved')}</AppText>
          <Button label={t('apply.status.goToJobs')} onPress={() => router.replace('/(provider)/jobs')} />
        </Card>
      )}
      {app.status === 'Rejected' && (
        <Card style={{ gap: space[2] }}>
          <AppText variant="h2">{t('apply.status.rejectedTitle')}</AppText>
          {reason ? <AppText>{reason}</AppText> : null}
          {app.reapplyAllowedFromUtc ? <AppText>{t('apply.status.reapplyFrom', { time: when(app.reapplyAllowedFromUtc) })}</AppText> : null}
          <Button variant="secondary" label={t('apply.status.contactSupport')} onPress={() => router.push('/cases/new')} />
        </Card>
      )}

      <AppText variant="h2">{t('apply.review.steps')}</AppText>
      <View style={{ gap: space[2] }}>
        {steps.map((step, i) => {
          const state = app.steps.find((s) => s.step === step)?.state ?? 'Missing'
          const Icon = state === 'Complete' ? CheckCircle2 : state === 'ChangesRequested' ? CircleAlert : Circle
          const tint = state === 'Complete' ? color.success : state === 'ChangesRequested' ? color.warning : color.textMuted
          return (
            <Pressable key={step} accessibilityRole="button" testID={`step-${step}`}
              accessibilityLabel={t(editable ? 'apply.review.editNamed' : 'apply.review.viewNamed', { step: t(`apply.stepName.${step}`) })}
              onPress={() => router.push({ pathname: '/apply/[step]', params: { step } })}
              style={({ pressed }) => [styles.step, pressed && { backgroundColor: color.primarySubtle }]}>
              <Icon color={tint} size={26} />
              <View style={{ flex: 1 }}>
                <AppText variant="small" tone="muted">{i + 1}</AppText>
                <AppText variant="bodyStrong">{t(`apply.stepName.${step}`)}</AppText>
                <AppText variant="small" style={{ color: tint }}>{t(`apply.stepState.${state}`)}</AppText>
              </View>
              <AppText variant="small" tone="primary">
                {editable ? (state === 'Missing' ? t('apply.review.start') : t('common.edit')) : t('apply.review.view')}
              </AppText>
              <ChevronRight color={color.primary} size={20} />
            </Pressable>
          )
        })}
      </View>

      {editable && <SubmitPanel app={app} />}

      {app.history.length > 0 && (
        <Card style={{ gap: space[1] }}>
          <AppText variant="h2">{t('apply.status.earlier')}</AppText>
          {app.history.map((h) => (
            <AppText key={h.applicationId} variant="small" tone="muted">
              {t(`apply.statusName.${h.status}`)} · {when(h.reviewedAtUtc ?? h.submittedAtUtc)}{h.reason ? ` · ${h.reason}` : ''}
            </AppText>
          ))}
        </Card>
      )}
    </Screen>
  )
}

/** P-08: confirm the information is true and accept the provider agreement version the API asks for. */
function SubmitPanel({ app }: { app: Application }) {
  const { t } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [confirmed, setConfirmed] = useState(false)
  const [asking, setAsking] = useState(false)
  const complete = app.steps.every((s) => s.state === 'Complete')
  const submit = useMutation({
    meta: { blocking: 'mobile.busy.sendingApplication' },
    mutationFn: () => applicationsApi.submit(app.applicationId, app.providerAgreementVersion),
    onSuccess: () => {
      setAsking(false)
      void queryClient.invalidateQueries({ queryKey: myApplicationsKey })
      void queryClient.invalidateQueries({ queryKey: applicationKey(app.applicationId) })
    },
    onError: () => setAsking(false),
  })
  const incomplete = submit.error instanceof ApiError && submit.error.code === 'APPLICATION_INCOMPLETE'
    ? Object.keys(submit.error.fieldErrors) : []

  return (
    <Card style={{ gap: space[3] }} testID="submit-panel">
      <AppText variant="h2">{t('apply.review.submitTitle')}</AppText>
      <AppText>{t('apply.review.next')}</AppText>
      {!complete && <Banner tone="info">{t('apply.review.finishFirst')}</Banner>}
      {incomplete.length > 0 && (
        <Banner tone="danger">{t('apply.review.incomplete', { steps: incomplete.map((s) => t(`apply.stepName.${s}`, { defaultValue: s })).join(', ') })}</Banner>
      )}
      {submit.isError && incomplete.length === 0 && <Banner tone="danger">{submitError(t, submit.error)}</Banner>}
      <Checkbox label={`${t('apply.review.confirm')} ${t('apply.review.agreement')}`} checked={confirmed} onChange={setConfirmed} testID="confirm-true" />
      <Button variant="link" label={t('mobile.readAgreement')} onPress={() => void Linking.openURL(`${webBase}/help/terms`)} />
      {asking ? (
        <ConfirmBox message={t('apply.review.askBody')} confirmLabel={t('apply.review.submit')}
          busy={submit.isPending} onConfirm={() => submit.mutate()} onCancel={() => setAsking(false)} />
      ) : (
        <>
          <Button label={t('apply.review.submit')} disabled={!online || !complete || !confirmed || submit.isPending}
            onPress={() => setAsking(true)} testID="send-application" />
          {!online && <AppText variant="small" tone="muted">{t('apply.needsInternet')}</AppText>}
        </>
      )}
    </Card>
  )
}

function submitError(t: ReturnType<typeof useTranslation>['t'], error: unknown) {
  if (error instanceof ApiError && error.code === 'INVALID_STATE_TRANSITION') return t('apply.error.alreadySubmitted')
  if (error instanceof ApiError && error.code === 'TERMS_VERSION_OUTDATED') return t('apply.error.termsChanged')
  return errorText(t, error)
}

const styles = StyleSheet.create({
  chipRow: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  step: { flexDirection: 'row', alignItems: 'center', gap: space[3], minHeight: touchTarget + 16, padding: space[3],
    borderRadius: radius.md, borderWidth: 1, borderColor: color.border, backgroundColor: color.surface },
})
