import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { moneyApi, type EarningRow, type EarningsPage as Page, type EarningsSummary } from '../../api/payments'
import { useMe } from '../../auth/useMe'
import { Banner, TextField } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { formatDay } from '../../format/dates'
import { formatMoney, nepalDateOf, nepalToday } from '../../format/format'
import { localDigits } from '../../i18n'
import styles from './Money.module.css'
import { periodRange, type Period } from './period'

const periods: Period[] = ['thisWeek', 'lastWeek', 'thisMonth', 'custom']

/**
 * P-17 Earnings (individual worker) and CO-07 Earnings & reports (company admin): per booking gross, commission, net,
 * payment and payout status, with the summary cards (cash commission owed, next Friday payout). Company members never
 * see money (D-016).
 */
export function EarningsPage() {
  const { t } = useTranslation()
  const me = useMe()
  const role = me.data?.activeRole
  if (me.isPending) return <LoadingState />
  if (role === 'CompanyMember') {
    return (
      <>
        <h1>{t('money.title')}</h1>
        <Banner tone="info">{t('money.companyManages')}</Banner>
      </>
    )
  }
  return <Earnings company={role === 'CompanyAdmin'} />
}

function Earnings({ company }: { company: boolean }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [period, setPeriod] = useState<Period>('thisMonth')
  const [custom, setCustom] = useState(() => periodRange('thisMonth'))
  const [tab, setTab] = useState<'bookings' | 'reports'>('bookings')
  const range = period === 'custom' ? custom : periodRange(period)
  const customInvalid = period === 'custom' && (!custom.from || !custom.to || custom.from > custom.to)

  const earnings = useQuery({
    queryKey: ['work', 'earnings', company, range.from, range.to, lang],
    queryFn: () => (company ? moneyApi.companyEarnings(range.from, range.to) : moneyApi.earnings(range.from, range.to)),
    enabled: !customInvalid,
  })
  const summary = useQuery({
    queryKey: ['work', 'earnings-summary', range.from, range.to, lang],
    queryFn: () => moneyApi.summary(range.from, range.to),
    enabled: !company && !customInvalid,
  })
  const report = useQuery({
    queryKey: ['work', 'company-report', range.from, range.to, lang],
    queryFn: () => moneyApi.companyReport(range.from, range.to),
    enabled: company && tab === 'reports' && !customInvalid,
  })

  const sum = company ? earnings.data?.summary ?? undefined : summary.data

  return (
    <>
      <h1>{t(company ? 'money.companyTitle' : 'money.title')}</h1>
      <p><Link to="/work/payouts">{t('money.payoutDetails')}</Link></p>

      <div className={styles.periods} role="group" aria-label={t('money.period')}>
        {periods.map((p) => (
          <button key={p} type="button" aria-pressed={period === p} onClick={() => setPeriod(p)}>{t(`money.periods.${p}`)}</button>
        ))}
      </div>
      {period === 'custom' && (
        <div className={styles.custom}>
          <TextField label={t('money.from')} type="date" value={custom.from} max={nepalToday()}
            onChange={(e) => setCustom((c) => ({ ...c, from: e.target.value }))} />
          <TextField label={t('money.to')} type="date" value={custom.to} max={nepalToday()}
            onChange={(e) => setCustom((c) => ({ ...c, to: e.target.value }))}
            error={customInvalid ? t('money.rangeInvalid') : undefined} />
        </div>
      )}

      {sum && <SummaryCards summary={sum} />}

      {company && (
        <div className={styles.tabs} role="tablist">
          <button type="button" role="tab" aria-selected={tab === 'bookings'} onClick={() => setTab('bookings')}>{t('money.bookingsTab')}</button>
          <button type="button" role="tab" aria-selected={tab === 'reports'} onClick={() => setTab('reports')}>{t('money.reportsTab')}</button>
        </div>
      )}

      {tab === 'reports' && company ? (
        report.isPending ? <LoadingState /> : report.isError ? <ErrorState error={report.error} onRetry={() => void report.refetch()} /> : (
          <section className={styles.stat} style={{ gap: 'var(--space-3)' }}>
            <h2>{t('money.jobsByMember')}</h2>
            {report.data.jobsCompletedByMember.length === 0 ? <p>{t('money.noJobs')}</p> : (
              <ul className={styles.rows}>
                {report.data.jobsCompletedByMember.map((m, i) => (
                  <li key={i}><span>{m.member ?? t('money.unassigned')}</span><span>{localDigits(m.completed, lang)}</span></li>
                ))}
              </ul>
            )}
            <ul className={styles.rows}>
              <li><span>{t('money.cancellations')}</span><span>{localDigits(report.data.cancellationsByCompany, lang)}</span></li>
              <li><span>{t('money.rating')}</span><span>{report.data.averageRating === null ? '—'
                : `${localDigits(report.data.averageRating.toFixed(1), lang)} (${localDigits(report.data.ratingCount, lang)})`}</span></li>
              <li><span>{t('money.acceptTime')}</span><span>{report.data.medianAcceptMinutes === null ? '—'
                : t('money.minutes', { n: localDigits(Math.round(report.data.medianAcceptMinutes), lang) })}</span></li>
            </ul>
          </section>
        )
      ) : earnings.isPending && !customInvalid ? <LoadingState /> : earnings.isError
        ? <ErrorState error={earnings.error} onRetry={() => void earnings.refetch()} />
        : earnings.data && <Rows page={earnings.data} company={company} />}
    </>
  )
}

function SummaryCards({ summary }: { summary: EarningsSummary }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const m = (n: number) => formatMoney(n, lang)
  const next = summary.nextPayout
  return (
    <div className={styles.cards}>
      <div className={styles.stat}><span>{t('money.gross')}</span><strong>{m(summary.gross)}</strong></div>
      <div className={styles.stat}><span>{t('money.commission')}</span><strong>{m(summary.commission)}</strong></div>
      <div className={`${styles.stat} ${styles.net}`}><span>{t('money.net')}</span><strong>{m(summary.net)}</strong></div>
      <div className={`${styles.stat} ${styles.owed}`}><span>{t('money.cashOwed')}</span><strong>{m(summary.cashCommissionOwed)}</strong>
        <Link to="/work/payouts">{t('money.seeDetails')}</Link></div>
      <div className={`${styles.stat} ${styles.next}`}><span>{t('money.nextPayout', { date: formatDay(next.expectedDate, lang) })}</span>
        <strong>{m(next.estimatedAmount)}</strong>
        {next.heldAmount > 0 && <span>{t('money.held', { money: m(next.heldAmount) })}</span>}
        {next.payoutAccountStatus !== 'Active' && <Link to="/work/payouts">{t(`money.account.${next.payoutAccountStatus}`)}</Link>}
      </div>
    </div>
  )
}

function Rows({ page, company }: { page: Page; company: boolean }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const m = (n: number) => formatMoney(n, lang)
  if (page.items.length === 0 && page.deductions.length === 0) return <EmptyState message={t('money.empty')} />
  const disputed = page.items.some((r) => r.payoutStatus === 'OnHoldDispute')
  return (
    <>
      {disputed && <Banner tone="warning">{t('money.disputePaused')}</Banner>}
      <div className={styles.tableWrap}>
        <table className={styles.table}>
          <thead>
            <tr>
              <th>{t('money.col.date')}</th><th>{t('money.col.job')}</th>{company && <th>{t('money.col.member')}</th>}
              <th>{t('money.col.method')}</th><th className={styles.num}>{t('money.gross')}</th>
              <th className={styles.num}>{t('money.commission')}</th><th className={styles.num}>{t('money.net')}</th>
              <th>{t('money.col.payment')}</th><th>{t('money.col.payout')}</th>
            </tr>
          </thead>
          <tbody>
            {page.items.map((r) => (
              <tr key={r.bookingPublicId}>
                <td>{formatDay(nepalDateOf(r.completedAtUtc), lang)}</td>
                <td><Link to={`/work/jobs/${r.bookingPublicId}`}>{r.service}</Link><br /><span className={formStyles.helper}>{r.bookingNumber}</span></td>
                {company && <td>{r.member?.firstName ?? '—'}</td>}
                <td>{t(`money.method.${r.method}`)}</td>
                <td className={styles.num}>{m(r.gross)}</td>
                <td className={styles.num}>{m(r.commission)} <span className={formStyles.helper}>({localDigits(r.commissionPercent, lang)}%)</span></td>
                <td className={styles.num}><strong>{m(r.net)}</strong></td>
                <td className={styles.status}>{t(`payStatus.${r.paymentStatus}`, { defaultValue: r.paymentStatus })}</td>
                <td className={styles.status}><PayoutStatus row={r} /></td>
              </tr>
            ))}
            {page.deductions.map((d, i) => (
              <tr key={`d${i}`}>
                <td>{d.payoutDate ? formatDay(d.payoutDate, lang) : '—'}</td>
                <td colSpan={company ? 5 : 4}>{t('money.refundRecovered')}{d.bookingNumber && <> · {d.bookingNumber}</>}</td>
                <td className={`${styles.num} ${styles.minus}`}>{m(d.amount)}</td>
                <td colSpan={2} />
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}

function PayoutStatus({ row }: { row: EarningRow }) {
  const { t, i18n } = useTranslation()
  const tone = row.payoutStatus.startsWith('OnHold') ? styles.held
    : row.payoutStatus === 'IncludedInPayout' || row.payoutStatus === 'Settled' ? styles.included : undefined
  return (
    <span className={tone}>{t(`payoutStatus.${row.payoutStatus}`, {
      defaultValue: row.payoutStatus, date: row.payoutDate ? formatDay(row.payoutDate, i18n.language) : '',
    })}</span>
  )
}
