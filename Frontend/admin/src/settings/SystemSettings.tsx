import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { settings } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { TextField } from '../components/Field'
import { dateTime } from '../components/format'
import { Banner, Card } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { groupLabels, readOnlyLabels } from './labels'

type Group = Schemas['SettingGroup']

/** AD-15 system settings: whole numbers within the server's range, saved per group with a reason. */
export function SystemSettings() {
  const view = useQuery({ queryKey: ['settings'], queryFn: settings.get })
  if (view.isLoading) return <LoadingState rows={8} />
  if (view.error || !view.data) return <ErrorState error={view.error} onRetry={() => view.refetch()} />
  return (
    <>
      <Banner>Changes apply to new items only. Bookings, requests, invitations and cases already started keep the value in force when they started.</Banner>
      {(view.data.groups ?? []).map((g) => <GroupForm key={`${g.group}-${g.etag}`} group={g} onSaved={() => view.refetch()} />)}
      <Card title="Fixed for now">
        <dl className={styles.facts}>
          {(view.data.readOnly ?? []).map((r) => <FragmentRow key={r.key} label={readOnlyLabels[r.key ?? ''] ?? r.key ?? ''} value={r.value ?? ''} />)}
        </dl>
        <p className="muted">These are set in the code or wait for an open decision; they can't be changed here.</p>
      </Card>
    </>
  )
}

function FragmentRow({ label, value }: { label: string; value: string }) {
  return <><dt>{label}</dt><dd>{value}</dd></>
}

function GroupForm({ group, onSaved }: { group: Group; onSaved: () => Promise<unknown> }) {
  const online = useOnline()
  const items = group.items ?? []
  const [values, setValues] = useState<Record<string, string>>(() => Object.fromEntries(items.map((i) => [i.key!, i.value ?? ''])))
  const [confirming, setConfirming] = useState(false)
  const errors = Object.fromEntries(items.map((i) => {
    const text = values[i.key!] ?? ''
    const n = Number(text)
    return [i.key!, /^\d+$/.test(text) && n >= (i.min ?? 0) && n <= (i.max ?? Number.MAX_SAFE_INTEGER) ? null : `Use a whole number from ${i.min} to ${i.max}.`]
  }))
  const quoteClash = group.group === 'quotes' && Number(values['quote.validity-default-days']) > Number(values['quote.validity-max-days'])
  const changed = items.filter((i) => values[i.key!] !== (i.value ?? ''))
  const valid = Object.values(errors).every((e) => !e) && !quoteClash

  return (
    <Card title={groupLabels[group.group ?? ''] ?? group.group ?? ''}
      actions={<Button small disabled={!online || changed.length === 0 || !valid} onClick={() => setConfirming(true)}>Save changes</Button>}>
      <div className={styles.grid2}>
        {items.map((i) => (
          <TextField key={i.key} label={i.description ?? i.key ?? ''} inputMode="numeric" value={values[i.key!]}
            onChange={(e) => setValues({ ...values, [i.key!]: e.target.value.trim() })}
            error={errors[i.key!] ?? undefined}
            hint={`${i.min}–${i.max} ${i.unit} · default ${i.defaultValue}${i.lastChanged ? ` · changed by ${i.lastChanged.by} ${dateTime(i.lastChanged.atUtc)}` : ''}`} />
        ))}
      </div>
      {quoteClash && <p className={styles.filterError} role="alert">The default quote validity can't be longer than the longest allowed.</p>}
      <SensitiveDialog open={confirming} title={`Save ${groupLabels[group.group ?? '']?.toLowerCase() ?? group.group}`} actionLabel="Save"
        consequence={<>
          <ul className={styles.list}>
            {changed.map((i) => <li key={i.key}><span>{i.description}</span><span><s>{i.value}</s> → <strong>{values[i.key!]}</strong> {i.unit}</span></li>)}
          </ul>
          New items use the new values; anything already started keeps the old ones.
        </>}
        onClose={() => setConfirming(false)} onReload={() => onSaved()}
        onConfirm={async (reason, key) => {
          await settings.save(group.group!, changed.map((i) => ({ key: i.key, value: values[i.key!] })), reason, group.etag ?? null, key)
          showToast('Settings saved')
          setConfirming(false)
          await onSaved()
        }} />
    </Card>
  )
}
