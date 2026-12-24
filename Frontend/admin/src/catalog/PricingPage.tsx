import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { pricing } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip } from '../components/Chip'
import { Dialog } from '../components/Dialog'
import { TextArea, TextField } from '../components/Field'
import { dateTime, money } from '../components/format'
import { Banner, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { basisLabels, modeLabels } from './labels'
import styles from './Catalog.module.css'

type Rule = Schemas['PricingRule']
type Commission = Schemas['CommissionItem']
type Tab = 'ranges' | 'fees' | 'commission'

const moneyPattern = /^\d{1,7}(\.\d{1,2})?$/

function parseMoney(text: string): number | null | 'invalid' {
  const t = text.trim().replace(/,/g, '')
  if (!t) return null
  return moneyPattern.test(t) ? Number(t) : 'invalid'
}

const pricingReasons = [
  { code: 'market-rates', label: 'Market rates changed' },
  { code: 'correction', label: 'Correcting a mistake' },
  { code: 'policy', label: 'Policy change' },
  { code: 'other', label: 'Other' },
]

/** AD-06: price ranges, visit / inspection fees and commission. Changes apply to new bookings only. */
export default function PricingPage() {
  const [tab, setTab] = useState<Tab>('ranges')
  return (
    <>
      <PageHeader title="Pricing & commission" />
      <Banner>Changes apply to new bookings only. Existing bookings keep their price, fees and commission.</Banner>
      <div className={styles.tabs} role="tablist" aria-label="Pricing sections">
        {([['ranges', 'Price ranges'], ['fees', 'Fees'], ['commission', 'Commission']] as [Tab, string][]).map(([key, label]) => (
          <button key={key} role="tab" type="button" aria-selected={tab === key} className={tab === key ? styles.tabOn : ''}
            onClick={() => setTab(key)}>{label}</button>
        ))}
      </div>
      {tab === 'commission' ? <CommissionTab /> : <RulesTab fees={tab === 'fees'} />}
    </>
  )
}

function RulesTab({ fees }: { fees: boolean }) {
  const online = useOnline()
  const rules = useQuery({ queryKey: ['pricing-rules'], queryFn: pricing.rules })
  const [editing, setEditing] = useState<Rule | null>(null)
  if (rules.isLoading) return <LoadingState rows={8} />
  if (rules.error || !rules.data) return <ErrorState error={rules.error} onRetry={() => rules.refetch()} />
  const items = (rules.data.items ?? []).filter((r) => fees || r.bookingMode !== 'Quotation')
  return (
    <>
      {fees && rules.data.feeAmountsNote && <Banner tone="warning">{rules.data.feeAmountsNote}</Banner>}
      {items.length === 0 ? <EmptyState message="No services to price yet." /> : (
        <div className={styles.tableWrap}>
          <table className={styles.table}>
            <caption className="visually-hidden">{fees ? 'Fees' : 'Price ranges'}</caption>
            <thead>
              <tr>
                <th>Service</th><th>Category</th>
                {fees ? <><th>Visit fee</th><th>Inspection fee</th><th>Disclosure</th></> : <><th>Basis</th><th>Range</th><th>Providers</th></>}
                <th>Last changed</th><th aria-label="Actions" />
              </tr>
            </thead>
            <tbody>
              {items.map((r) => (
                <tr key={r.servicePublicId}>
                  <td><strong>{r.service}</strong><div className="muted" style={{ fontSize: 13 }}>{modeLabels[r.bookingMode ?? ''] ?? r.bookingMode}</div></td>
                  <td>{r.category}</td>
                  {fees ? <>
                    <td className="num">{r.visitFee != null ? money(r.visitFee) : '—'}</td>
                    <td className="num">{r.inspectionFee != null ? money(r.inspectionFee) : '—'}</td>
                    <td style={{ maxWidth: 280 }}>{r.feeDisclosureEn ?? <span className="muted">—</span>}</td>
                  </> : <>
                    <td>{basisLabels[r.priceBasis ?? ''] ?? '—'}</td>
                    <td className="num">{r.minPrice != null && r.maxPrice != null ? `${money(r.minPrice)} – ${money(r.maxPrice)}` : <Chip tone="warning">Not set</Chip>}</td>
                    <td className="num">{r.providersWithRates ?? 0}{(r.inactiveRates ?? 0) > 0 && <div><Chip tone="warning">{r.inactiveRates} out of range</Chip></div>}</td>
                  </>}
                  <td>{r.lastChanged ? <>{dateTime(r.lastChanged.atUtc)}<div className="muted" style={{ fontSize: 13 }}>{r.lastChanged.by}</div></> : <span className="muted">—</span>}</td>
                  <td className={styles.actions}><Button small variant="ghost" disabled={!online} onClick={() => setEditing(r)}>Edit</Button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {editing && <RuleEditor rule={editing} fees={fees} onClose={() => setEditing(null)} />}
    </>
  )
}

/** Enter values → check impact (preview) → confirm in the sensitive dialog with the affected providers listed. */
function RuleEditor({ rule, fees, onClose }: { rule: Rule; fees: boolean; onClose: () => void }) {
  const queryClient = useQueryClient()
  const toText = (n?: number | null) => (n != null ? String(n) : '')
  const [min, setMin] = useState(toText(rule.minPrice))
  const [max, setMax] = useState(toText(rule.maxPrice))
  const [visit, setVisit] = useState(toText(rule.visitFee))
  const [inspection, setInspection] = useState(toText(rule.inspectionFee))
  const [disclosureEn, setDisclosureEn] = useState(rule.feeDisclosureEn ?? '')
  const [disclosureNe, setDisclosureNe] = useState(rule.feeDisclosureNe ?? '')
  const [preview, setPreview] = useState<Schemas['PricePreview'] | null>(null)
  const [checking, setChecking] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const [touched, setTouched] = useState(false)

  const values = { min: parseMoney(min), max: parseMoney(max), visit: parseMoney(visit), inspection: parseMoney(inspection) }
  const needsRange = rule.bookingMode !== 'Quotation'
  const problems: Record<string, string> = {}
  for (const [k, v] of Object.entries(values)) if (v === 'invalid') problems[k] = 'Enter an amount in rupees (up to 2 decimals).'
  if (!problems.min && !problems.max) {
    if (needsRange && (values.min === null || values.max === null)) problems.max = 'Fixed-price services need both a minimum and a maximum.'
    else if ((values.min === null) !== (values.max === null)) problems.max = 'Enter both a minimum and a maximum, or neither.'
    else if (typeof values.min === 'number' && typeof values.max === 'number' && values.min > values.max) problems.max = 'The maximum must be at least the minimum.'
    else if (values.max === 0) problems.max = 'The maximum must be more than 0.'
  }
  if (disclosureEn.length > 500) problems.disclosureEn = 'Up to 500 characters.'
  if (disclosureNe.length > 500) problems.disclosureNe = 'Up to 500 characters.'
  const show = (k: string) => (touched ? problems[k] : undefined)

  async function check() {
    setTouched(true)
    if (Object.keys(problems).length) return
    setChecking(true)
    setError(null)
    try {
      setPreview(await pricing.preview(rule.servicePublicId!, values.min as number | null, values.max as number | null))
    } catch (e) {
      setError(e)
    } finally {
      setChecking(false)
    }
  }

  const affected = preview?.affectedProviderCount ?? 0
  const rangeText = typeof values.min === 'number' && typeof values.max === 'number' ? `${money(values.min)} – ${money(values.max)}` : 'no range'
  const oldRange = rule.minPrice != null && rule.maxPrice != null ? `${money(rule.minPrice)} – ${money(rule.maxPrice)}` : 'no range'

  return (
    <>
      <Dialog open={!preview} wide title={`${fees ? 'Fees' : 'Price range'}: ${rule.service}`} onClose={onClose} busy={checking}
        footer={<><Button variant="secondary" onClick={onClose} disabled={checking}>Cancel</Button><Button busy={checking} onClick={check}>Check impact</Button></>}>
        {fees ? (
          <div className={styles.formGrid}>
            <TextField label="Visit fee (Rs.)" inputMode="decimal" value={visit} onChange={(e) => setVisit(e.target.value)} error={show('visit')} optional />
            <TextField label="Inspection fee (Rs.)" inputMode="decimal" value={inspection} onChange={(e) => setInspection(e.target.value)} error={show('inspection')} optional />
            <TextArea label="What customers are told (English)" value={disclosureEn} onChange={(e) => setDisclosureEn(e.target.value)} error={show('disclosureEn')} optional maxLength={500} />
            <TextArea label="What customers are told (Nepali)" lang="ne" value={disclosureNe} onChange={(e) => setDisclosureNe(e.target.value)} error={show('disclosureNe')} optional maxLength={500} />
          </div>
        ) : (
          <div className={styles.twoCol}>
            <TextField label="Minimum (Rs.)" inputMode="decimal" value={min} onChange={(e) => setMin(e.target.value)} error={show('min')} />
            <TextField label="Maximum (Rs.)" inputMode="decimal" value={max} onChange={(e) => setMax(e.target.value)} error={show('max')} />
          </div>
        )}
        <p className="muted">Next you'll see how many providers this affects before anything is saved.</p>
        <InlineError error={error} />
      </Dialog>
      <SensitiveDialog open={!!preview} title={fees ? `Change fees for ${rule.service}?` : `Change the price range for ${rule.service}?`}
        reasons={pricingReasons} actionLabel="Save change"
        consequence={<>
          {!fees && <div className={styles.change}><span className={styles.from}>{oldRange}</span> → <span>{rangeText}</span></div>}
          {affected > 0
            ? <><strong>{affected} provider{affected === 1 ? '' : 's'}</strong> have rates outside this range. Their rates stop being bookable until they update them, and they are notified.</>
            : <>No provider rates fall outside this range.</>}
          {' '}Existing bookings keep their price.
        </>}
        onClose={() => setPreview(null)}
        onReload={async () => { setPreview(null); await queryClient.invalidateQueries({ queryKey: ['pricing-rules'] }); onClose() }}
        onConfirm={async (reason, key) => {
          const result = await pricing.update(rule.servicePublicId!, {
            minPrice: values.min as number | null, maxPrice: values.max as number | null,
            visitFee: values.visit as number | null, inspectionFee: values.inspection as number | null,
            feeDisclosureEn: disclosureEn.trim() || null, feeDisclosureNe: disclosureNe.trim() || null,
            expectedAffectedProviderCount: affected, reason,
          }, rule.etag ?? null, key)
          showToast(result.ratesMadeInactive ? `Saved — ${result.ratesMadeInactive} provider rates need updating` : 'Saved')
          await queryClient.invalidateQueries({ queryKey: ['pricing-rules'] })
          await queryClient.invalidateQueries({ queryKey: ['services'] })
          onClose()
        }}>
        {(preview?.affectedProviders?.length ?? 0) > 0 && (
          <ul style={{ maxHeight: 160, overflow: 'auto', margin: '0 0 12px', paddingLeft: 20, font: 'var(--font-small)' }}>
            {preview!.affectedProviders!.map((p) => <li key={p.providerPublicId}>{p.displayName} — {money(p.rate)}</li>)}
          </ul>
        )}
      </SensitiveDialog>
    </>
  )
}

function CommissionTab() {
  const online = useOnline()
  const queryClient = useQueryClient()
  const list = useQuery({ queryKey: ['commission'], queryFn: pricing.commission })
  const [editing, setEditing] = useState<Commission | null>(null)
  const [percent, setPercent] = useState('')
  const [history, setHistory] = useState<Commission | null>(null)
  if (list.isLoading) return <LoadingState rows={6} />
  if (list.error || !list.data) return <ErrorState error={list.error} onRetry={() => list.refetch()} />
  const items = list.data.items ?? []
  const value = Number(percent)
  const percentError = percent.trim() === '' || !/^\d{1,3}(\.\d{1,2})?$/.test(percent.trim()) || value > 100
    ? 'Enter 0–100 with up to 2 decimals.' : null

  return (
    <>
      {items.length === 0 ? <EmptyState message="Add categories first." /> : (
        <div className={styles.tableWrap}>
          <table className={styles.table}>
            <caption className="visually-hidden">Commission by category</caption>
            <thead><tr><th>Category</th><th>Commission</th><th>Effective from</th><th>Changed by</th><th aria-label="Actions" /></tr></thead>
            <tbody>
              {items.map((c) => (
                <tr key={c.categoryPublicId}>
                  <td><strong>{c.category}</strong></td>
                  <td className="num">{c.commissionPercent != null ? `${c.commissionPercent}%` : <Chip tone="warning">Not set</Chip>}</td>
                  <td>{c.effectiveFromUtc ? dateTime(c.effectiveFromUtc) : '—'}</td>
                  <td>{c.changedBy ?? '—'}</td>
                  <td className={styles.actions}>
                    <Button small variant="ghost" onClick={() => setHistory(c)}>History</Button>
                    <Button small variant="secondary" disabled={!online} onClick={() => { setEditing(c); setPercent(c.commissionPercent != null ? String(c.commissionPercent) : '') }}>Change</Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {editing && (
        <SensitiveDialog open title={`Change commission for ${editing.category}?`} reasons={pricingReasons} actionLabel="Save commission"
          canConfirm={!percentError}
          consequence={<>
            <div className={styles.change}><span className={styles.from}>{editing.commissionPercent != null ? `${editing.commissionPercent}%` : 'not set'}</span> → <span>{percentError ? '…' : `${value}%`}</span></div>
            Applies to bookings created from now on. Existing bookings keep their commission.
          </>}
          onClose={() => setEditing(null)} onReload={() => { setEditing(null); void list.refetch() }}
          onConfirm={async (reason, key) => {
            await pricing.changeCommission(editing.categoryPublicId!, value, reason, editing.etag ?? null, key)
            showToast(`Commission for ${editing.category} is now ${value}%`)
            await queryClient.invalidateQueries({ queryKey: ['commission'] })
            await queryClient.invalidateQueries({ queryKey: ['categories'] })
          }}>
          <TextField label="New commission (%)" inputMode="decimal" value={percent} onChange={(e) => setPercent(e.target.value)}
            error={percent ? percentError : null} />
        </SensitiveDialog>
      )}
      {history && <HistoryDialog item={history} onClose={() => setHistory(null)} />}
    </>
  )
}

function HistoryDialog({ item, onClose }: { item: Commission; onClose: () => void }) {
  const history = useQuery({ queryKey: ['commission-history', item.categoryPublicId], queryFn: () => pricing.history(item.categoryPublicId!) })
  return (
    <Dialog open title={`Commission history: ${item.category}`} onClose={onClose}
      footer={<Button variant="secondary" onClick={onClose}>Close</Button>}>
      {history.isLoading && <LoadingState rows={3} />}
      <InlineError error={history.error} />
      {history.data && ((history.data.items?.length ?? 0) === 0 ? <p className="muted">No changes yet.</p> : (
        <ol style={{ listStyle: 'none', padding: 0, margin: 0, display: 'grid', gap: 12 }}>
          {history.data.items!.map((v, i) => (
            <li key={i} style={{ display: 'flex', justifyContent: 'space-between', gap: 12, font: 'var(--font-small)' }}>
              <strong className="num">{v.commissionPercent}%</strong>
              <span className="muted">{dateTime(v.effectiveFromUtc)} → {v.effectiveToUtc ? dateTime(v.effectiveToUtc) : 'now'}{v.createdBy ? ` · ${v.createdBy}` : ''}</span>
            </li>
          ))}
        </ol>
      ))}
    </Dialog>
  )
}
