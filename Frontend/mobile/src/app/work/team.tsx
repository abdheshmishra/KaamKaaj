import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { companyApi, type TeamInvitation, type TeamMember } from '../../api/company'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { Segments } from '../../components/Segments'
import { SignedInOnly } from '../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { localDigits } from '../../i18n'
import { formatDayTime, formatMonthYear } from '../../lib/format'
import { space } from '../../theme'
import { IdCheckChip } from '../../work/jobParts'
import { readiness, teamKey } from '../../work/team'

type Tab = 'all' | 'active' | 'pending' | 'invited' | 'removed'
const tabList: Tab[] = ['all', 'active', 'pending', 'invited', 'removed']

export default function TeamScreen() {
  return <SignedInOnly><Team /></SignedInOnly>
}

/**
 * CO-03 Team for company admins: members with their ID check, whether they can be given jobs and their job counts,
 * and open invitations. Inviting and removing stay on the website for now (D-089). Members' ID documents are never
 * shown to the company (FR-COM-018).
 */
function Team() {
  const { t } = useTranslation()
  const [tab, setTab] = useState<Tab>('all')
  const team = useQuery({ queryKey: teamKey, queryFn: companyApi.team })
  if (team.isPending) return <Screen back title={t('company.team.title')}><LoadingState /></Screen>
  if (team.isError) return <Screen back title={t('company.team.title')}><ErrorState error={team.error} onRetry={() => void team.refetch()} /></Screen>
  const { members, invitations } = team.data
  const open = invitations.filter((i) => i.status === 'Pending')
  const shownMembers = members.filter((m) => tab === 'all' || (tab === 'active' && m.status === 'Active' && m.canBeAssigned)
    || (tab === 'pending' && m.status === 'Active' && !m.canBeAssigned) || (tab === 'removed' && m.status === 'Deactivated'))
  const shownInvitations = tab === 'all' ? open : tab === 'invited' ? invitations : []
  return (
    <Screen back title={t('company.team.title')} onRefresh={() => void team.refetch()} refreshing={team.isRefetching}>
      <Banner tone="info">{t('company.team.onWebsite')}</Banner>
      <Segments label={t('company.team.title')} value={tab} onChange={setTab} testID="team-tab"
        options={tabList.map((v) => ({ value: v, label: t(`company.team.tab.${v}`) }))} />
      {shownMembers.length === 0 && shownInvitations.length === 0
        ? <EmptyState message={members.length <= 1 && invitations.length === 0 ? t('company.team.empty') : t('company.team.emptyTab')} />
        : (
          <>
            {shownMembers.map((m) => <MemberRow key={m.memberId} member={m} />)}
            {shownInvitations.length > 0 && <AppText variant="h2">{t('company.team.invitations')}</AppText>}
            {shownInvitations.map((i) => <InvitationRow key={i.invitationId} invitation={i} />)}
          </>
        )}
    </Screen>
  )
}

function MemberRow({ member: m }: { member: TeamMember }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const state = readiness(t, m)
  return (
    <Card style={styles.row} testID={`member-${m.memberId}`}>
      <View style={styles.top}>
        <AppText variant="bodyStrong" style={styles.grow}>{m.fullName ?? m.phone}{m.isMe ? ` · ${t('company.team.you')}` : ''}</AppText>
        <IdCheckChip status={m.kycStatus} />
      </View>
      <AppText variant="small" tone="muted">
        {m.phone} · {t(m.isOwner ? 'company.team.owner' : m.memberRole === 'CompanyAdmin' ? 'company.team.admin' : 'company.team.member')}
      </AppText>
      <AppText variant="small" tone={state.ready ? 'muted' : 'warning'}>{state.text}</AppText>
      <AppText variant="small" tone="muted">
        {t('company.team.counts', { upcoming: localDigits(m.upcomingJobCount, lang), done: localDigits(m.completedJobCount, lang) })}
        {' · '}{m.status === 'Deactivated' && m.deactivatedAtUtc
          ? t('company.team.removedOn', { date: formatDayTime(m.deactivatedAtUtc, lang) })
          : t('company.team.joined', { date: formatMonthYear(m.joinedAtUtc.slice(0, 10), lang) })}
      </AppText>
    </Card>
  )
}

function InvitationRow({ invitation: i }: { invitation: TeamInvitation }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  return (
    <Card style={styles.row}>
      <AppText variant="bodyStrong">{i.displayName ?? i.maskedPhone}</AppText>
      <AppText variant="small" tone="muted">{i.maskedPhone} · {t('company.team.invitedOn', { date: formatDayTime(i.invitedAtUtc, lang) })}</AppText>
      {i.status === 'Pending'
        ? <AppText variant="small" tone="muted">{t('company.team.expires', { time: formatDayTime(i.expiresAtUtc, lang) })}</AppText>
        : <AppText variant="small" tone="muted">{t(`company.invitationStatus.${i.status}`, { defaultValue: i.status })}</AppText>}
    </Card>
  )
}

const styles = StyleSheet.create({
  row: { gap: space[1] },
  top: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  grow: { flex: 1 },
})
