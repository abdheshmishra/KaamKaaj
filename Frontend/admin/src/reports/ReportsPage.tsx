import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { reports, type ReportFilters, type ReportResult } from '../api/endpoints'
import { Button } from '../components/Button'
import { DataTable, type Column } from '../components/DataTable'
import { addDays, date, money, today } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'

/** The seven reports (AD-13, server `ReportService.Reports`). */
const reportNames: Record<string, string> = {
  bookings: 'Bookings', 'revenue-commission': 'Revenue & commission', 'cash-vs-online': 'Cash vs online', refunds: 'Refunds',
  'payouts-settlements': 'Payouts & settlements', 'provider-performance': 'Provider performance', 'pilot-metrics': 'Pilot metrics',
}

/** Column and total names as people read them; anything not listed is spelled out from its code. */
const columnLabels: Record<string, string> = {
  date: 'Day', created: 'Created', completed: 'Completed', cancelled: 'Cancelled', completedAmount: 'Completed value',
  commissionEarned: 'Commission earned', jobValue: 'Job value', providerShare: 'Provider share',
  cashBookings: 'Cash bookings', cashAmount: 'Cash value', onlineBookings: 'Online bookings', onlineAmount: 'Online value',
  requested: 'Asked for', requestedAmount: 'Amount asked', approvedOrDone: 'Approved or done', approvedAmount: 'Amount approved',
  providerFault: 'Provider at fault', platformFault: 'Platform at fault',
  payoutsPaid: 'Payouts paid', payoutAmount: 'Paid out', cashCommissionDeducted: 'Cash commission deducted',
  refundRecoveryDeducted: 'Refunds recovered', cashCommissionSettled: 'Cash commission paid in',
  provider: 'Provider', providerType: 'Type', requests: 'Requests', cancelledByProvider: 'Cancelled by provider', disputes: 'Disputes',
  reviewsInRange: 'Reviews', averageRatingInRange: 'Rating (period)', ratingOverall: 'Rating (all time)', providers: 'Providers',
  searches: 'Searches', providerViews: 'Provider views', bookingsStarted: 'Bookings started', bookingsSubmitted: 'Bookings sent',
  quoteRequestsStarted: 'Quote requests started', quoteRequestsSubmitted: 'Quote requests sent', bookingsCompleted: 'Bookings completed',
  searchToBookingPercent: 'Search to booking (%)',
}

const textColumns = new Set(['date', 'provider', 'providerType'])

function label(key: string): string {
  return columnLabels[key] ?? key.replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/^./, (c) => c.toUpperCase())
}

/** Money columns end in Amount, Value, Share, Earned, Deducted or Settled. */
function isMoneyKey(key: string): boolean {
  return /(Amount|Value|Share|Earned|Deducted|Settled)$/.test(key)
}

function cell(key: string, value: unknown): string {
  if (value === null || value === undefined || value === '') return '—'
  if (key === 'date' && typeof value === 'string') return date(value)
  if (typeof value === 'number' && isMoneyKey(key)) return money(value)
  if (typeof value === 'number') return value.toLocaleString('en-IN', { maximumFractionDigits: 2 })
  return String(value)
}

/** AD-13: totals and daily or per-provider rows for a date range, with a CSV of the same rows. */
export default function ReportsPage() {
  const list = useListParams()
  const online = useOnline()
  const report = list.get('report') ?? 'bookings'
  const filters: ReportFilters = {
    from: list.get('from') ?? addDays(today(), -29), to: list.get('to') ?? today(),
    categoryId: list.get('categoryId'), municipalityId: list.get('municipalityId'), providerType: list.get('providerType'),
  }
  const district = list.get('districtId')
  const rangeError = filters.from > filters.to ? 'The start must be on or before the end.'
    : filters.to > today() ? "The end can't be in the future."
      : (new Date(filters.to).getTime() - new Date(filters.from).getTime()) / 86_400_000 + 1 > 366 ? 'Choose at most 366 days.' : null
  const result = useQuery({ queryKey: ['report', report, filters], queryFn: () => reports.run(report, filters), enabled: !rangeError, placeholderData: (p) => p })
  const categories = useQuery({ queryKey: ['public-categories'], queryFn: reports.categories, staleTime: 10 * 60_000 })
  const districts = useQuery({ queryKey: ['districts'], queryFn: reports.districts, staleTime: 10 * 60_000 })
  const municipalities = useQuery({ queryKey: ['municipalities', district], queryFn: () => reports.municipalities(Number(district)), enabled: !!district, staleTime: 10 * 60_000 })
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState<unknown>(null)

  async function exportCsv() {
    setExporting(true); setExportError(null)
    try {
      const { blob, fileName } = await reports.csv(report, filters)
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url; link.download = fileName
      document.body.appendChild(link); link.click(); link.remove()
      URL.revokeObjectURL(url)
      showToast(`Downloaded ${fileName}`)
    } catch (e) { setExportError(e) } finally { setExporting(false) }
  }

  const data: ReportResult | undefined = result.data
  return (
    <>
      <PageHeader title="Reports" subtitle="Totals only — no phone numbers or addresses. Days are Nepal days."
        actions={<Button variant="secondary" busy={exporting} disabled={!online || !data || !!rangeError} onClick={exportCsv}>Export CSV</Button>} />
      <div className={styles.tabs} role="tablist" aria-label="Report">
        {Object.entries(reportNames).map(([k, v]) => (
          <button key={k} role="tab" type="button" aria-selected={report === k} className={report === k ? styles.tabOn : ''}
            onClick={() => list.update({ report: k === 'bookings' ? null : k })}>{v}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <label className={styles.inline}>From <input type="date" value={filters.from} max={today()} onChange={(e) => list.update({ from: e.target.value })} /></label>
        <label className={styles.inline}>to <input type="date" value={filters.to} max={today()} onChange={(e) => list.update({ to: e.target.value })} /></label>
        <label className={styles.inline}>Category
          <select className={styles.selectInline} value={filters.categoryId ?? ''} onChange={(e) => list.update({ categoryId: e.target.value })}>
            <option value="">All</option>
            {(categories.data?.items ?? []).map((c) => <option key={c.categoryId} value={c.categoryId}>{c.nameEn ?? c.name}</option>)}
          </select>
        </label>
        <label className={styles.inline}>District
          <select className={styles.selectInline} value={district ?? ''} onChange={(e) => list.update({ districtId: e.target.value, municipalityId: null })}>
            <option value="">All</option>
            {(districts.data ?? []).map((d) => <option key={d.id} value={d.id}>{d.nameEn ?? d.name}</option>)}
          </select>
        </label>
        {district && (
          <label className={styles.inline}>Municipality
            <select className={styles.selectInline} value={filters.municipalityId ?? ''} onChange={(e) => list.update({ municipalityId: e.target.value })}>
              <option value="">All</option>
              {(municipalities.data?.items ?? []).map((m) => <option key={m.id} value={m.id}>{m.nameEn ?? m.name}</option>)}
            </select>
          </label>
        )}
        <label className={styles.inline}>Provider
          <select className={styles.selectInline} value={filters.providerType ?? ''} onChange={(e) => list.update({ providerType: e.target.value })}>
            <option value="">Any</option><option value="Individual">Individual</option><option value="Company">Company</option>
          </select>
        </label>
      </div>
      {rangeError && <Banner tone="warning">{rangeError}</Banner>}
      {exportError ? <InlineError error={exportError} /> : null}
      {result.isLoading && <LoadingState rows={8} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && !rangeError && (
        <>
          <Card title="Totals">
            <div className={styles.statGrid}>
              {Object.entries(data.summary ?? {}).map(([k, v]) => (
                <div key={k} className={styles.stat}><span>{label(k)}</span><strong>{cell(k, v)}</strong></div>
              ))}
            </div>
          </Card>
          <Card title={`${reportNames[report]} · ${date(data.from)} – ${date(data.to)}`}>
            {(data.rows?.length ?? 0) === 0 ? <EmptyState message="No data for this period." /> : (
              <DataTable caption={reportNames[report]} rows={data.rows.map((row, i) => ({ ...row, __row: String(i) }))} rowKey={(row) => String(row.__row)}
                columns={data.columns.map((c): Column<Record<string, unknown>> => ({
                  key: c, header: label(c), align: textColumns.has(c) ? 'left' : 'right', cell: (row) => cell(c, row[c]),
                }))} />
            )}
            {(data.notes ?? []).map((n) => <p key={n} className="muted">{n}</p>)}
          </Card>
        </>
      )}
    </>
  )
}
