import { useQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { moneyApi, type EarningRow, type EarningsSummary } from '../../api/payments'
import { useMe } from '../../auth/useMe'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { Fact, Section } from '../../components/Section'
import { Segments } from '../../components/Segments'
import { SignedInOnly } from '../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { localDigits } from '../../i18n'
import { formatDay, formatMoney, nepalDateOf } from '../../lib/format'
import { periodRange } from '../../payments/period'
import { color, radius, space } from '../../theme'

type Period = 'thisWeek' | 'lastWeek' | 'thisMonth'

export default function EarningsScreen() {
  return <SignedInOnly><Earnings /></SignedInOnly>
}

/**
 * P-17 Earnings (worker) and CO-07 Earnings & reports (company admin): summary cards (net, cash commission owed, next
 * Friday payout) and one card per job with gross, commission, net and payout status. Members never see money (D-016).
 */
function Earnings() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const me = useMe()
  const role = me.data?.activeRole
  const company = role === 'CompanyAdmin'
  const [period, setPeriod] = useState<Period>('thisMonth')
  const [tab, setTab] = useState<'bookings' | 'reports'>('bookings')
  const range = periodRange(period)
  const enabled = role !== undefined && role !== 'CompanyMember'
  const earnings = useQuery({
    queryKey: ['work', 'earnings', company, range.from, range.to, lang],
    queryFn: () => (company ? moneyApi.companyEarnings(range.from, range.to) : moneyApi.earnings(range.from, range.to)),
    enabled,
  })
  const summary = useQuery({
    queryKey: ['work', 'earnings-summary', range.from, range.to, lang], queryFn: () => moneyApi.summary(range.from, range.to),
    enabled: enabled && !company,
  })
  const report = useQuery({
    queryKey: ['work', 'company-report', range.from, range.to, lang], queryFn: () => moneyApi.companyReport(range.from, range.to),
    enabled: company && tab === 'reports',
  })

  if (me.isPending) return <Screen back><LoadingState /></Screen>
  if (role === 'CompanyMember') {
    return <Screen back title={t('money.title')}><Banner tone="info">{t('money.companyManages')}</Banner></Screen>
  }
  const sum = company ? earnings.data?.summary ?? undefined : summary.data
  const refresh = () => { void earnings.refetch(); if (!company) void summary.refetch(); if (tab === 'reports') void report.refetch() }

  return (
    <Screen back title={t(company ? 'money.companyTitle' : 'money.title')} onRefresh={refresh} refreshing={earnings.isRefetching}>
      <Segments label={t('money.period')} value={period} onChange={setPeriod} testID="period"
        options={(['thisWeek', 'lastWeek', 'thisMonth'] as const).map((p) => ({ value: p, label: t(`money.periods.${p}`) }))} />
      {sum && <SummaryCards summary={sum} />}
      <Button variant="link" label={t('money.payoutDetails')} onPress={() => router.push('/work/payouts')} testID="payout-details" />
      {company && (
        <Segments label={t('money.companyTitle')} value={tab} onChange={setTab}
          options={[{ value: 'bookings', label: t('money.bookingsTab') }, { value: 'reports', label: t('money.reportsTab') }]} />
      )}
      {company && tab === 'reports' ? (
        report.isPending ? <LoadingState /> : report.isError ? <ErrorState error={report.error} onRetry={() => void report.refetch()} /> : (
          <Section title={t('money.jobsByMember')}>
            {report.data.jobsCompletedByMember.length === 0 ? <AppText>{t('money.noJobs')}</AppText>
              : report.data.jobsCompletedByMember.map((m, i) => <Fact key={i} label={m.member ?? t('money.unassigned')} value={localDigits(m.completed, lang)} />)}
            <Fact label={t('money.cancellations')} value={localDigits(report.data.cancellationsByCompany, lang)} />
            <Fact label={t('money.rating')} value={report.data.averageRating === null ? '—'
              : `${localDigits(report.data.averageRating.toFixed(1), lang)} (${localDigits(report.data.ratingCount, lang)})`} />
            <Fact label={t('money.acceptTime')} value={report.data.medianAcceptMinutes === null ? '—'
              : t('money.minutes', { n: localDigits(Math.round(report.data.medianAcceptMinutes), lang) })} />
          </Section>
        )
      ) : earnings.isPending ? <LoadingState /> : earnings.isError ? <ErrorState error={earnings.error} onRetry={() => void earnings.refetch()} /> : (
        <>
          {earnings.data.items.some((r) => r.payoutStatus === 'OnHoldDispute') && <Banner tone="warning">{t('money.disputePaused')}</Banner>}
          {earnings.data.items.length === 0 && earnings.data.deductions.length === 0 && <EmptyState message={t('money.empty')} />}
          {earnings.data.items.map((r) => <EarningCard key={r.bookingPublicId} row={r} company={company} />)}
          {earnings.data.deductions.map((d, i) => (
            <Card key={`d${i}`} style={styles.card}>
              <AppText>{t('money.refundRecovered')}{d.bookingNumber ? ` · ${d.bookingNumber}` : ''}</AppText>
              <AppText variant="bodyStrong" tone="danger">− {formatMoney(d.amount, lang)}</AppText>
            </Card>
          ))}
        </>
      )}
    </Screen>
  )
}

function SummaryCards({ summary }: { summary: EarningsSummary }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const m = (n: number) => formatMoney(n, lang)
  const next = summary.nextPayout
  return (
    <View style={styles.cards} testID="summary">
      <Stat label={t('money.net')} value={m(summary.net)} accent={color.success} detail={`${t('money.gross')} ${m(summary.gross)} · ${t('money.commission')} ${m(summary.commission)}`} />
      <Stat label={t('money.cashOwed')} value={m(summary.cashCommissionOwed)} accent={color.accent} />
      <Stat label={t('money.nextPayout', { date: formatDay(next.expectedDate, lang) })} value={m(next.estimatedAmount)} accent={color.primary}
        detail={[next.heldAmount > 0 ? t('money.held', { money: m(next.heldAmount) }) : null,
          next.payoutAccountStatus !== 'Active' ? t(`money.account.${next.payoutAccountStatus}`) : null].filter(Boolean).join(' · ') || undefined} />
    </View>
  )
}

function Stat({ label, value, accent, detail }: { label: string; value: string; accent: string; detail?: string }) {
  return (
    <View style={[styles.stat, { borderTopColor: accent }]}>
      <AppText variant="caption" tone="muted">{label}</AppText>
      <AppText variant="h2">{value}</AppText>
      {detail && <AppText variant="caption" tone="muted">{detail}</AppText>}
    </View>
  )
}

function EarningCard({ row, company }: { row: EarningRow; company: boolean }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const m = (n: number) => formatMoney(n, lang)
  const held = row.payoutStatus.startsWith('OnHold')
  const done = row.payoutStatus === 'IncludedInPayout' || row.payoutStatus === 'Settled'
  return (
    <Card style={styles.card}>
      <View style={styles.row}>
        <AppText variant="bodyStrong" style={styles.grow}>{row.service}</AppText>
        <AppText variant="bodyStrong">{m(row.net)}</AppText>
      </View>
      <AppText variant="small" tone="muted">
        {[formatDay(nepalDateOf(row.completedAtUtc), lang), row.bookingNumber, t(`money.method.${row.method}`),
          company ? row.member?.firstName ?? null : null].filter(Boolean).join(' · ')}
      </AppText>
      <AppText variant="small">{t('money.gross')} {m(row.gross)} · {t('money.commission')} {m(row.commission)} ({localDigits(row.commissionPercent, lang)}%)</AppText>
      <AppText variant="small" tone={held ? 'warning' : done ? 'success' : 'muted'}>
        {t(`payoutStatus.${row.payoutStatus}`, { defaultValue: row.payoutStatus, date: row.payoutDate ? formatDay(row.payoutDate, lang) : '' })}
      </AppText>
    </Card>
  )
}

const styles = StyleSheet.create({
  cards: { gap: space[3] },
  stat: { gap: space[1], padding: space[4], borderRadius: radius.md, backgroundColor: color.surface, borderWidth: 1,
    borderColor: color.border, borderTopWidth: 4 },
  card: { gap: space[1] },
  row: { flexDirection: 'row', gap: space[3], alignItems: 'center' },
  grow: { flex: 1 },
})
