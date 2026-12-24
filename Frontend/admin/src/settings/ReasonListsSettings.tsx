import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { newIdempotencyKey } from '../api/client'
import { settings } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { ActiveChip, Chip } from '../components/Chip'
import { DataTable, type Column } from '../components/DataTable'
import { SelectField, TextField } from '../components/Field'
import { Card } from '../components/Page'
import { Dialog } from '../components/Dialog'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { reasonListLabels } from './labels'

type Reason = Schemas['AdminReasonItem']

interface Draft { code: string; labelEn: string; labelNe: string; requiresText: boolean; isCustomerCaused: boolean; sortOrder: string; isActive: boolean }

const emptyDraft: Draft = { code: '', labelEn: '', labelNe: '', requiresText: false, isCustomerCaused: false, sortOrder: '100', isActive: true }

/** AD-15 reason lists: the choices people pick from, in English and Nepali. Codes never change; old ones are switched off. */
export function ReasonListsSettings() {
  const list = useListParams()
  const online = useOnline()
  const listCode = list.get('list') ?? 'customer-cancel'
  const result = useQuery({ queryKey: ['admin-reasons', listCode], queryFn: () => settings.reasons(listCode) })
  const [editing, setEditing] = useState<{ item: Reason | null; draft: Draft } | null>(null)

  const columns: Column<Reason>[] = [
    { key: 'label', header: 'Reason', cell: (r) => <div className={styles.stack}><strong>{r.labelEn}</strong><span lang="ne">{r.labelNe}</span></div> },
    { key: 'code', header: 'Code', cell: (r) => <code>{r.code}</code> },
    { key: 'flags', header: 'Rules', cell: (r) => <span className={styles.toolbar}>{r.requiresText && <Chip>Needs details</Chip>}{r.isCustomerCaused && <Chip tone="warning">Customer caused</Chip>}</span> },
    { key: 'order', header: 'Order', align: 'right', cell: (r) => r.sortOrder },
    { key: 'active', header: 'Status', cell: (r) => <ActiveChip active={r.isActive} /> },
    { key: 'edit', header: '', cell: (r) => <Button small variant="secondary" disabled={!online} onClick={() => setEditing({ item: r, draft: {
      code: r.code ?? '', labelEn: r.labelEn ?? '', labelNe: r.labelNe ?? '', requiresText: !!r.requiresText, isCustomerCaused: !!r.isCustomerCaused,
      sortOrder: String(r.sortOrder ?? 0), isActive: !!r.isActive } })}>Edit</Button> },
  ]

  return (
    <>
      <div className={styles.filters}>
        <SelectField label="List" value={listCode} onChange={(e) => list.update({ list: e.target.value === 'customer-cancel' ? null : e.target.value })}>
          {Object.entries(reasonListLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
        </SelectField>
        <Button disabled={!online} onClick={() => setEditing({ item: null, draft: emptyDraft })}>Add reason</Button>
      </div>
      <Card>
        {result.isLoading && <LoadingState rows={5} />}
        {result.error && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
        {result.data && (result.data.items?.length ?? 0) === 0 && <EmptyState message="This list has no reasons yet." />}
        {result.data && (result.data.items?.length ?? 0) > 0 &&
          <DataTable caption={reasonListLabels[listCode] ?? listCode} columns={columns} rows={result.data.items ?? []} rowKey={(r) => r.code!} />}
        <p className="muted">Switched-off reasons stay on old records but can't be chosen. A code can't be changed or reused.</p>
      </Card>
      {editing && <ReasonDialog listCode={listCode} item={editing.item} initial={editing.draft} onClose={() => setEditing(null)}
        onSaved={async () => { setEditing(null); await result.refetch() }} onReload={() => result.refetch()} />}
    </>
  )
}

function ReasonDialog({ listCode, item, initial, onClose, onSaved, onReload }: {
  listCode: string; item: Reason | null; initial: Draft; onClose: () => void; onSaved: () => Promise<void>; onReload: () => Promise<unknown>
}) {
  const [d, setD] = useState(initial)
  const set = (changes: Partial<Draft>) => setD({ ...d, ...changes })
  const codeOk = /^[a-z0-9]+(-[a-z0-9]+)*$/.test(d.code) && d.code.length <= 50
  const order = Number(d.sortOrder)
  const orderOk = /^\d+$/.test(d.sortOrder) && order <= 1000
  const labelsOk = d.labelEn.trim().length > 0 && d.labelEn.length <= 150 && d.labelNe.trim().length > 0 && d.labelNe.length <= 150
  const ready = (item !== null || codeOk) && orderOk && labelsOk
  const [key] = useState(newIdempotencyKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  async function save() {
    setBusy(true); setError(null)
    try {
      const body = { labelEn: d.labelEn.trim(), labelNe: d.labelNe.trim(), requiresText: d.requiresText, isCustomerCaused: d.isCustomerCaused, sortOrder: order }
      if (item) await settings.updateReason(listCode, item.code!, { ...body, isActive: d.isActive }, item.etag ?? null, key)
      else await settings.addReason({ ...body, listCode, code: d.code }, key)
      showToast(item ? 'Reason saved' : 'Reason added')
      await onSaved()
    } catch (e) { setError(e) } finally { setBusy(false) }
  }
  return (
    <Dialog open title={item ? `Edit “${item.labelEn}”` : `Add a reason to ${reasonListLabels[listCode]?.toLowerCase() ?? listCode}`} onClose={onClose} busy={busy}
      footer={<><Button variant="secondary" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!ready} onClick={save}>{item ? 'Save reason' : 'Add reason'}</Button></>}>
      <p>{item ? 'Changes show in apps and admin screens straight away. Records that already used this reason keep it.' : 'The reason can be chosen straight away.'}</p>
      {item ? <p>Code: <code>{item.code}</code></p> : (
        <TextField label="Code" value={d.code} maxLength={50} onChange={(e) => set({ code: e.target.value.trim().toLowerCase() })}
          hint="Lower-case words joined by hyphens, e.g. found-cheaper. It can't be changed later."
          error={d.code && !codeOk ? 'Use lower-case letters and numbers, joined by hyphens.' : undefined} />
      )}
      <TextField label="Label (English)" value={d.labelEn} maxLength={150} onChange={(e) => set({ labelEn: e.target.value })} />
      <TextField label="Label (Nepali)" lang="ne" value={d.labelNe} maxLength={150} onChange={(e) => set({ labelNe: e.target.value })} />
      <TextField label="Order" inputMode="numeric" value={d.sortOrder} onChange={(e) => set({ sortOrder: e.target.value.trim() })}
        hint="Lower numbers show first (0–1000)." error={!orderOk ? 'Use a whole number from 0 to 1000.' : undefined} />
      <label className={styles.check}><input type="checkbox" checked={d.requiresText} onChange={(e) => set({ requiresText: e.target.checked })} /> Ask for details when this is chosen</label>
      <label className={styles.check}><input type="checkbox" checked={d.isCustomerCaused} onChange={(e) => set({ isCustomerCaused: e.target.checked })} /> Counts as caused by the customer</label>
      {item && <label className={styles.check}><input type="checkbox" checked={d.isActive} onChange={(e) => set({ isActive: e.target.checked })} /> Can be chosen</label>}
      <p className="muted">This change is logged with your name and the time.</p>
      {error ? <InlineError error={error} /> : null}
      {error ? <Button small variant="secondary" onClick={() => onReload()}>Reload the list</Button> : null}
    </Dialog>
  )
}
