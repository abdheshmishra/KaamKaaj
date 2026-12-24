import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useCallback } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { companyApi } from '../../api/company'
import { workApi } from '../../api/work'
import { ApplicationHome } from '../../apply/ApplicationHome'
import { usePendingApplication } from '../../apply/useApplication'
import { RestrictedNotice } from '../../account/RestrictedNotice'
import { useMe } from '../../auth/useMe'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { BrandBand } from '../../components/BrandBand'
import { Bell } from '../../notifications/Bell'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { PushPrompt } from '../../components/PushPrompt'
import { localDigits } from '../../i18n'
import { errorText } from '../../lib/errorText'
import { nepalDateOf, nepalToday } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'
import { useRefreshOnFocus } from '../../lib/useRefreshOnFocus'
import { color, radius, space } from '../../theme'
import { JobCard } from '../../work/jobParts'
import { dutyKey, jobsKey } from '../../work/queryKeys'

/**
 * Provider home. Until the sign-up is approved it shows the application (jobs and duty are refused before then); a
 * re-review round of an approved provider keeps the normal home (D-079).
 */
export default function ProviderHome() {
  const pending = usePendingApplication()
  if (pending.failed) return <Screen><ErrorState error={pending.failed.error} onRetry={() => void pending.failed?.refetch()} /></Screen>
  if (pending.loading) return <Screen><LoadingState /></Screen>
  if (pending.app) return <Screen><ApplicationHome app={pending.app} /></Screen>
  return <WorkHome />
}

/**
 * P-10 provider home (D-076): greeting, on / off duty, how many new requests and jobs, and today's jobs. Company
 * admins have no duty switch or personal inbox: they see the company inbox counts and a link to their team (CO-05,
 * CO-03).
 */
function WorkHome() {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const me = useMe()
  const role = me.data?.activeRole
  const hasInbox = role === 'IndividualWorker'
  const company = role === 'CompanyAdmin'
  const hasDuty = role === 'IndividualWorker' || role === 'CompanyMember'
  const inbox = useQuery({ queryKey: jobsKey('inbox'), queryFn: () => workApi.jobs('inbox'), enabled: hasInbox })
  // A company has no own 'today' list: today's jobs are its active jobs that start today (Nepal time).
  const today = useQuery({
    queryKey: company ? ['work', 'jobs', 'company', 'active', 'today'] : jobsKey('today'),
    queryFn: company
      ? async () => {
        const list = await companyApi.jobs('active')
        return { ...list, items: list.items.filter((job) => nepalDateOf(job.slotStartUtc) === nepalToday()) }
      }
      : () => workApi.jobs('today'),
    enabled: role !== undefined,
  })
  const upcoming = useQuery({ queryKey: jobsKey('upcoming'), queryFn: () => workApi.jobs('upcoming'), enabled: role !== undefined && !company })
  const companyNew = useQuery({ queryKey: ['work', 'jobs', 'company', 'new', 'home'], queryFn: () => companyApi.jobs('new'), enabled: company })
  const companyAction = useQuery({ queryKey: ['work', 'jobs', 'company', 'needs-action', 'home'], queryFn: () => companyApi.jobs('needs-action'), enabled: company })
  // Stable, so coming back to Home reloads once (a new function each render would reload in a loop).
  const refresh = useCallback(() => void queryClient.invalidateQueries({ queryKey: ['work'] }), [queryClient])
  useRefreshOnFocus(refresh)

  if (me.isError) return <Screen><ErrorState error={me.error} onRetry={() => void me.refetch()} /></Screen>
  if (!me.data) return <Screen><LoadingState /></Screen>
  const firstName = me.data.fullName?.trim().split(/\s+/)[0]
  const pendingRequests = (page?: { jobRequests: { myResponse: string }[] | null; items: unknown[] }) =>
    page ? page.items.length + (page.jobRequests ?? []).filter((r) => r.myResponse === 'Pending').length : undefined
  const tiles: { view: string; label: string; count: number | undefined }[] = company ? [
    { view: 'new', label: t('company.tab.new'), count: pendingRequests(companyNew.data) },
    { view: 'needs-action', label: t('company.tab.needs-action'), count: companyAction.data?.items.length },
    { view: 'active', label: t('work.tab.today'), count: today.data?.items.length },
  ] : [
    ...(hasInbox ? [{ view: 'inbox', label: t('work.tab.inbox'), count: pendingRequests(inbox.data) }] : []),
    { view: 'today', label: t('work.tab.today'), count: today.data?.items.length },
    { view: 'upcoming', label: t('work.tab.upcoming'), count: upcoming.data?.items.length },
  ]

  return (
    <Screen onRefresh={refresh} refreshing={today.isRefetching}>
      <BrandBand>
        <View style={styles.bell}><Bell /></View>
        <AppText variant="caption" tone="onPrimary">{t('work.kicker').toUpperCase()}</AppText>
        <AppText variant="display" tone="onPrimary" style={styles.besideBell}>{firstName ? t('home.greeting', { name: firstName }) : t('work.title')}</AppText>
        {hasDuty ? <DutySwitch /> : <AppText tone="onPrimary">{t('work.adminIntro')}</AppText>}
        {company && (
          <Pressable accessibilityRole="button" onPress={() => router.push('/work/team')} style={styles.onBand} testID="team">
            <AppText variant="bodyStrong" style={{ color: color.primary }}>{t('company.team.open')}</AppText>
          </Pressable>
        )}
      </BrandBand>
      <RestrictedNotice />

      <PushPrompt reason={t('mobile.push.reasonJobs')} />

      <View style={styles.tiles}>
        {tiles.map((tile) => (
          <Pressable key={tile.view} accessibilityRole="link" style={styles.tile} testID={`tile-${tile.view}`}
            onPress={() => router.navigate({ pathname: '/jobs', params: { tab: tile.view, at: String(Date.now()) } })}>
            <AppText variant="h1" style={{ color: color.primary }}>{tile.count === undefined ? '…' : localDigits(tile.count, i18n.language)}</AppText>
            <AppText variant="small" tone="muted">{tile.label}</AppText>
          </Pressable>
        ))}
      </View>

      <AppText variant="h2">{t('work.todayTitle')}</AppText>
      {today.isPending ? <LoadingState />
        : today.isError ? <ErrorState error={today.error} onRetry={() => void today.refetch()} />
          : today.data.items.length === 0 ? <EmptyState message={t('work.empty.today')} />
            : today.data.items.map((job) => <JobCard key={job.publicId} job={job} />)}
    </Screen>
  )
}

/** On duty = new requests can reach me (FR-WRK-009). Saved with the version the API sent (If-Match). */
function DutySwitch() {
  const { t } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const duty = useQuery({ queryKey: dutyKey, queryFn: workApi.duty })
  const save = useMutation({
    mutationFn: (isOnDuty: boolean) => workApi.setDuty(isOnDuty, duty.data?.etag ?? null),
    onSuccess: (fresh) => {
      queryClient.setQueryData(dutyKey, fresh)
      void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
    },
  })
  if (duty.isPending) return <AppText tone="onPrimary">{t('state.loading')}</AppText>
  if (duty.isError) return <Card><ErrorState error={duty.error} onRetry={() => void duty.refetch()} /></Card>
  const on = duty.data.data.isOnDuty
  return (
    <View style={styles.duty}>
      <View style={styles.dutyState} accessibilityRole="text" accessibilityLiveRegion="polite">
        <View style={[styles.dot, on && styles.dotOn]} />
        <AppText variant="bodyStrong" tone="onPrimary" testID="duty-state">{t(on ? 'work.duty.on' : 'work.duty.off')}</AppText>
      </View>
      <Card style={styles.dutyButton}>
        <Button variant="secondary" label={t(on ? 'work.duty.goOff' : 'work.duty.goOn')} busy={save.isPending} disabled={!online}
          onPress={() => save.mutate(!on)} testID="duty-toggle" />
      </Card>
      {save.isError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
    </View>
  )
}

const styles = StyleSheet.create({
  bell: { position: 'absolute', top: space[4], right: space[4], zIndex: 1 },
  besideBell: { paddingRight: 52 },
  tiles: { flexDirection: 'row', gap: space[3] },
  tile: { flex: 1, backgroundColor: color.surface, borderRadius: radius.md, borderWidth: 1, borderColor: color.border,
    padding: space[3], gap: space[1], minHeight: 84 },
  duty: { gap: space[3], marginTop: space[2] },
  dutyState: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  dot: { width: 12, height: 12, borderRadius: 6, backgroundColor: 'rgba(255,255,255,0.5)', borderWidth: 2, borderColor: '#fff' },
  dotOn: { backgroundColor: color.success },
  dutyButton: { padding: 0, borderWidth: 0, backgroundColor: 'transparent' },
  onBand: { alignSelf: 'flex-start', backgroundColor: color.surface, borderRadius: radius.md, paddingHorizontal: space[4],
    paddingVertical: space[3], marginTop: space[2] },
})
