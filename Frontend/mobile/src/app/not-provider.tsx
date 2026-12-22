import { useMutation, useQueryClient } from '@tanstack/react-query'
import { router, type Href } from 'expo-router'
import { BadgeCheck, Building2, Camera, IdCard, Wrench } from 'lucide-react-native'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import type { RoleId } from '../api/account'
import { applicationsApi, stepsFor, type ApplicationSummary } from '../api/applications'
import { ApiError, newIdempotencyKey } from '../api/client'
import { companyApi } from '../api/company'
import { mainApplication, myApplicationsKey, useMyApplications } from '../apply/useApplication'
import { useMe, useSignOut } from '../auth/useMe'
import { useSwitchRole } from '../auth/useSwitchRole'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { StatusChip } from '../components/BookingParts'
import { BrandBand } from '../components/BrandBand'
import { Button } from '../components/Button'
import { Card } from '../components/Card'
import { ChoiceList } from '../components/Choice'
import { ConfirmBox } from '../components/ConfirmBox'
import { RoleSwitch } from '../components/RoleSwitch'
import { Screen } from '../components/Screen'
import { ErrorState, LoadingState } from '../components/States'
import { errorText } from '../lib/errorText'
import { formatDayTime } from '../lib/format'
import { useOnline } from '../lib/useOnline'
import { color, space } from '../theme'
import { companyErrorText } from '../work/companyErrorText'

const roleFor: Record<'Individual' | 'Company', RoleId> = { Individual: 'IndividualWorker', Company: 'CompanyAdmin' }

/**
 * P-01 "Work with us" in the provider app, for someone whose active role isn't a provider role: start an application
 * as an individual worker or a company, continue the one already started, join a company that invited them, or
 * continue as a provider role they already have. Starting grants the provider role; the app switches to it and
 * opens the first step (D-079, D-090).
 */
export default function NotProvider() {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const me = useMe()
  const signOut = useSignOut()
  const mine = useMyApplications()
  const queryClient = useQueryClient()
  const switchRole = useSwitchRole()
  const [type, setType] = useState<'Individual' | 'Company'>('Individual')
  const start = useMutation({
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: (chosen: 'Individual' | 'Company') => applicationsApi.start(chosen),
    onSuccess: (_created, chosen) => {
      void queryClient.invalidateQueries({ queryKey: myApplicationsKey })
      // The new role is on the account now; the session still has the old one until it switches.
      switchRole.mutate({ role: roleFor[chosen], then: { pathname: '/apply/[step]', params: { step: stepsFor(chosen)[0] } } })
    },
  })

  if (mine.isError) return <Screen><ErrorState error={mine.error} onRetry={() => void mine.refetch()} /></Screen>
  if (mine.isPending || !me.data) return <Screen><LoadingState /></Screen>
  const existing = mainApplication(mine.data.items, undefined)
  const busy = start.isPending || switchRole.isPending
  const failure = start.error ?? switchRole.error
  const existingRole = existing && (existing.type === 'Individual' || existing.type === 'Company') ? roleFor[existing.type] : undefined

  function open(summary: ApplicationSummary) {
    const then: Href = '/apply/review'
    switchRole.mutate({ role: roleFor[summary.type as 'Individual' | 'Company'], then })
  }

  return (
    <Screen>
      <BrandBand>
        <AppText variant="caption" tone="onPrimary">{t('mobile.providerApp').toUpperCase()}</AppText>
        <AppText variant="display" tone="onPrimary">{t('apply.start.title')}</AppText>
        <AppText tone="onPrimary">{t('apply.start.intro')}</AppText>
      </BrandBand>

      <Card style={{ gap: space[2] }}>
        <AppText variant="bodyStrong">{t('apply.start.needsLabel')}</AppText>
        {[{ Icon: IdCard, text: t('apply.start.need1') }, { Icon: Camera, text: t('apply.start.need2') }, { Icon: BadgeCheck, text: t('apply.start.need3') }]
          .map(({ Icon, text }) => (
            <View key={text} style={styles.need}>
              <Icon color={color.primary} size={22} />
              <AppText style={{ flex: 1 }}>{text}</AppText>
            </View>
          ))}
      </Card>

      <RoleSwitch roles={me.data.roles.map((r) => r.role).filter((r) => r !== existingRole)} active={me.data.activeRole} />
      {mine.data.pendingInvitation && <JoinCompany invitation={mine.data.pendingInvitation} />}
      {failure && <Banner tone="danger">{startError(t, failure, i18n.language)}</Banner>}

      {existing ? (
        <Card style={{ gap: space[3] }} testID="existing-application">
          <AppText variant="h2">{t(existing.status === 'Draft' ? 'apply.start.continueTitle' : 'apply.start.yourApplication')}</AppText>
          <View style={styles.chipRow}>
            <StatusChip label={t(`apply.statusName.${existing.status}`)} tone="info" />
            <AppText variant="small" tone="muted">{t(`apply.typeName.${existing.type}`)}</AppText>
          </View>
          {existingRole ? (
            <Button disabled={!online} busy={busy} onPress={() => open(existing)} testID="continue-application"
              label={t(existing.status === 'Draft' || existing.status === 'ChangesRequested' ? 'apply.start.continue' : 'apply.start.seeStatus')} />
          ) : <AppText tone="muted">{t('apply.start.memberTrack')}</AppText>}
        </Card>
      ) : (
        <Card style={{ gap: space[3] }}>
          <ChoiceList label={t('apply.start.how')} value={type} onChange={(v) => setType(v as 'Individual' | 'Company')} testID="apply-type"
            options={(['Individual', 'Company'] as const).map((option) => ({
              value: option, label: t(`apply.start.${option}`), detail: t(`apply.start.${option}About`),
            }))} />
          <View style={styles.need}>
            {type === 'Individual' ? <Wrench color={color.textMuted} size={18} /> : <Building2 color={color.textMuted} size={18} />}
            <AppText variant="small" tone="muted" style={{ flex: 1 }}>{t('mobile.applyTime')}</AppText>
          </View>
          <Button label={busy ? t('common.sending') : t('apply.start.start')} disabled={!online} busy={busy}
            onPress={() => start.mutate(type)} testID="start-application" />
          {!online && <AppText variant="small" tone="muted">{t('apply.needsInternet')}</AppText>}
        </Card>
      )}

      <Button variant="link" label={t('account.signOut')} onPress={() => void signOut().then(() => router.replace('/welcome'))} />
    </Screen>
  )
}

function startError(t: ReturnType<typeof useTranslation>['t'], error: unknown, language: string) {
  if (error instanceof ApiError) {
    if (error.code === 'PROVIDER_IDENTITY_CONFLICT') return t('apply.error.identityConflict')
    if (error.code === 'REAPPLY_NOT_YET_ALLOWED') {
      const from = error.details.reapplyAllowedFromUtc
      return t('apply.error.reapplyFrom', { time: typeof from === 'string' ? formatDayTime(from, language) : '' })
    }
    if (error.code === 'APPLICATION_ALREADY_OPEN') return t('apply.error.alreadyOpen')
  }
  return errorText(t, error)
}

/** The invitation card (P-01 → P-22): join the company from here, without the SMS link. */
function JoinCompany({ invitation }: { invitation: { invitationId: string; companyTradeName: string; expiresAtUtc: string } }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const switchRole = useSwitchRole()
  const [confirming, setConfirming] = useState(false)
  const key = useRef(newIdempotencyKey())
  const join = useMutation({
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: () => companyApi.acceptInApp(invitation.invitationId, key.current),
    onSuccess: () => switchRole.mutate({ role: 'CompanyMember', then: '/apply/review' }),
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = newIdempotencyKey()
    },
  })
  const name = invitation.companyTradeName
  const failure = join.error ?? switchRole.error
  return (
    <Card style={{ gap: space[2] }} testID="invitation">
      <AppText variant="h2">{t('apply.start.invited', { name })}</AppText>
      <AppText variant="small" tone="muted">{t('company.join.expires', { time: formatDayTime(invitation.expiresAtUtc, i18n.language) })} {t('company.join.means4')}</AppText>
      {failure && <Banner tone="danger">{companyErrorText(t, failure)}</Banner>}
      {confirming ? (
        <ConfirmBox message={t('company.join.sure', { name })} confirmLabel={t('company.join.accept')}
          busy={join.isPending || switchRole.isPending} onConfirm={() => join.mutate()} onCancel={() => setConfirming(false)} />
      ) : <Button label={t('company.join.accept')} disabled={!online} onPress={() => setConfirming(true)} testID="join-company" />}
    </Card>
  )
}

const styles = StyleSheet.create({
  need: { flexDirection: 'row', alignItems: 'center', gap: space[3] },
  chipRow: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
})
