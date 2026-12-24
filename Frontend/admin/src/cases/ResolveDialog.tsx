import { useState } from 'react'
import { ApiError, newIdempotencyKey } from '../api/client'
import { cases } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Dialog } from '../components/Dialog'
import { TextArea, TextField } from '../components/Field'
import { money, today, words } from '../components/format'
import { isConflict, loggedNotice } from '../components/dialogRules'
import { InlineError } from '../components/States'
import styles from '../components/Screens.module.css'
import { useOnline } from '../components/useOnline'
import { OutcomeEditor } from './OutcomeEditor'
import { outcomesOf, type OutcomeState } from './outcomes'

type Detail = Schemas['AdminCaseDetail']

/** Seeds the editor with the agent's latest recommendation, so the admin starts from it. */
function fromRecommendation(d: Detail): OutcomeState {
  const latest = d.recommendations?.[d.recommendations.length - 1]
  const state: OutcomeState = {}
  for (const o of latest?.outcomes ?? []) {
    state[o.outcome ?? ''] = { on: true, amount: o.amount != null ? String(o.amount) : '', faultParty: o.faultParty ?? '', details: o.details ?? '' }
  }
  return state
}

/**
 * AD-11 resolution: choose outcomes, check the money effect with the preview (nothing is changed), then confirm.
 * One Idempotency-Key per opening; a stale case (412) offers Reload.
 */
export function ResolveDialog({ detail, open, onClose, onDone, onReload }: {
  detail: Detail; open: boolean; onClose: () => void; onDone: (result: Schemas['CaseResolved']) => void; onReload: () => void
}) {
  const online = useOnline()
  const pay = detail.payment
  const [state, setState] = useState<OutcomeState>(() => fromRecommendation(detail))
  const [reworkNote, setReworkNote] = useState('')
  const [reworkDate, setReworkDate] = useState('')
  const [toParties, setToParties] = useState('')
  const [internal, setInternal] = useState('')
  const [preview, setPreview] = useState<Schemas['CaseResolutionPreview'] | null>(null)
  const [busy, setBusy] = useState<'preview' | 'resolve' | null>(null)
  const [error, setError] = useState<unknown>(null)
  const [touched, setTouched] = useState(false)
  const [key, setKey] = useState(newIdempotencyKey)

  const { outcomes, problem } = outcomesOf(state, pay?.refundable)
  const rework = !!state.Rework?.on
  const reworkProblem = rework && (reworkNote.trim().length < 10 || !reworkDate) ? 'Describe the rework (10–500 characters) and choose its day.' : null
  const partiesProblem = toParties.trim().length < 10 ? 'Explain the decision to both sides in 10 to 1,000 characters.' : null
  const body: Schemas['CaseResolveRequest'] = {
    outcomes,
    rework: rework ? { note: reworkNote.trim(), targetDate: reworkDate || null } : undefined,
    reasonToParties: toParties.trim(),
    internalNote: internal.trim() || null,
  }

  function edit<T>(setter: (v: T) => void) {
    return (v: T) => { setter(v); setPreview(null) }
  }

  function close() {
    if (busy) return
    setError(null)
    setPreview(null)
    setTouched(false)
    setKey(newIdempotencyKey())
    onClose()
  }

  async function check() {
    setTouched(true)
    if (problem || reworkProblem) return
    setBusy('preview')
    setError(null)
    try {
      setPreview(await cases.preview(detail.casePublicId!, body))
    } catch (e) {
      setError(e)
    } finally {
      setBusy(null)
    }
  }

  async function resolve() {
    setTouched(true)
    if (problem || reworkProblem || partiesProblem || !preview) return
    setBusy('resolve')
    setError(null)
    try {
      const result = await cases.resolve(detail.casePublicId!, body, detail.etag ?? null, key)
      setBusy(null)
      onDone(result)
      close()
    } catch (e) {
      setBusy(null)
      setError(e)
      if (e instanceof ApiError && !e.isNetwork) setKey(newIdempotencyKey())
    }
  }

  const conflict = isConflict(error)
  return (
    <Dialog open={open} title={`Resolve ${detail.caseNumber}`} onClose={close} busy={!!busy} wide
      footer={<>
        <Button variant="secondary" onClick={close} disabled={!!busy}>Cancel</Button>
        {conflict
          ? <Button onClick={() => { close(); onReload() }}>Reload</Button>
          : <>
              <Button variant="secondary" busy={busy === 'preview'} disabled={!online || !!busy} onClick={check}>Check the effect</Button>
              <Button busy={busy === 'resolve'} disabled={!online || !!busy || !preview} onClick={resolve}>Resolve case</Button>
            </>}
      </>}>
      {pay && (
        <p className="muted">
          {pay.moneyPaid ? `Paid ${money(pay.amountPaid)} (${pay.method}) · up to ${money(pay.refundable)} can be refunded.` : pay.amountDue ? `Not paid yet · ${money(pay.amountDue)} due (${pay.method}).` : 'Nothing paid and nothing due: no money outcome applies.'}
        </p>
      )}
      {(detail.recommendations?.length ?? 0) > 0 && <p className="muted">Started from the support agent's recommendation — change it as you see fit.</p>}
      <OutcomeEditor value={state} onChange={edit(setState)} allowedMoney={pay?.allowedMoneyOutcomes} refundable={pay?.refundable} amountDue={pay?.amountDue} />
      {touched && problem && <p className={styles.filterError} role="alert">{problem}</p>}
      {rework && (
        <div className={styles.outcomeFields} style={{ marginBottom: 12 }}>
          <TextField label="Rework day" type="date" min={today()} value={reworkDate} onChange={(e) => edit(setReworkDate)(e.target.value)}
            hint="Same time of day as the original booking." />
          <TextArea label="What must be redone" value={reworkNote} maxLength={500} onChange={(e) => edit(setReworkNote)(e.target.value)}
            error={touched && reworkProblem ? reworkProblem : null} />
        </div>
      )}
      <div className={styles.fieldGap}>
        <TextArea label="Message to both sides" value={toParties} maxLength={1000} onChange={(e) => setToParties(e.target.value)}
          hint="The customer and the provider see this." error={touched && preview && partiesProblem ? partiesProblem : null} />
        <TextArea label="Internal note" optional value={internal} maxLength={2000} onChange={(e) => setInternal(e.target.value)} hint="Only staff see this." />
      </div>

      {preview && (
        <div className={styles.preview} aria-live="polite">
          <strong>What will happen</strong>
          <span>Booking ends as: {words(preview.finalBookingStatus)}</span>
          {(preview.refunds ?? []).map((r, i) => (
            <span key={i}>Refund {money(r.amount)} via {words(r.route)} · {r.faultParty === 'Provider' ? `provider bears ${money(r.providerBears)}` : `platform bears ${money(r.platformBears)}`}{r.commissionReversed ? ' · commission reversed' : ''}</span>
          ))}
          {preview.priceReduction && (
            <span>Price reduced by {money(preview.priceReduction.amount)} · customer pays {money(preview.priceReduction.customerPays)} · provider gets {money(preview.priceReduction.providerNet)}{preview.priceReduction.platformBears ? ` · platform bears ${money(preview.priceReduction.platformBears)}` : ''}</span>
          )}
          {preview.followUpBooking && <span>Rework booking on {preview.followUpBooking.targetDate}</span>}
          {preview.ledgerEffect && <span className="muted">{preview.ledgerEffect}</span>}
          {preview.pauseLifted && <span>Paused payouts for this booking are released.</span>}
        </div>
      )}
      {!preview && <p className="muted" style={{ marginTop: 12 }}>Check the effect first; nothing changes until you resolve.</p>}
      <p className="muted" style={{ marginTop: 12 }}>{loggedNotice}</p>
      {conflict ? <div className={styles.filterError} role="alert">This case changed since you opened it. Reload to see the latest version.</div> : <InlineError error={error} />}
    </Dialog>
  )
}
