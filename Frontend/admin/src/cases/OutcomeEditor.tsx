import { money } from '../components/format'
import styles from '../components/Screens.module.css'
import { moneyOutcomes, outcomeLabels, outcomeOrder } from './labels'
import { emptyChoice, type OutcomeState } from './outcomes'

/**
 * Outcome picker (AD-11 / SP-02): No action alone, at most one money outcome with who is at fault, warnings and a
 * rework visit. `allowedMoney` limits the money outcomes to what the booking's payment allows (admin side).
 */
export function OutcomeEditor({ value, onChange, allowedMoney, refundable, amountDue }: {
  value: OutcomeState
  onChange: (next: OutcomeState) => void
  allowedMoney?: string[] | null
  refundable?: number | null
  amountDue?: number | null
}) {
  const types = outcomeOrder.filter((t) => !moneyOutcomes.has(t) || !allowedMoney || allowedMoney.includes(t))
  function set(type: string, change: Partial<typeof emptyChoice>) {
    onChange({ ...value, [type]: { ...emptyChoice, ...value[type], ...change } })
  }
  return (
    <fieldset style={{ border: 'none', padding: 0, margin: 0 }}>
      <legend className="visually-hidden">Outcomes</legend>
      {types.map((type) => {
        const c = { ...emptyChoice, ...value[type] }
        const isMoney = moneyOutcomes.has(type)
        return (
          <div key={type} className={`${styles.outcome} ${c.on ? styles.on : ''}`}>
            <label className={styles.outcomeHead}>
              <input type="checkbox" checked={c.on} onChange={(e) => set(type, { on: e.target.checked })} />
              {outcomeLabels[type]}
              {type === 'FullRefund' && refundable != null && <span className="muted"> · {money(refundable)}</span>}
            </label>
            {c.on && (
              <div className={styles.outcomeFields}>
                {isMoney && type !== 'FullRefund' && (
                  <label className={styles.stack}>Amount (Rs.)
                    <input className={styles.selectInline} type="number" min="0" step="0.01" inputMode="decimal" value={c.amount}
                      onChange={(e) => set(type, { amount: e.target.value })}
                      aria-describedby={`${type}-limit`} />
                    <small id={`${type}-limit`} className="muted">
                      {type === 'PriceReduction' && amountDue != null ? `Less than ${money(amountDue)}` : refundable != null ? `Up to ${money(refundable)}` : ''}
                    </small>
                  </label>
                )}
                {isMoney && (
                  <label className={styles.stack}>Who is at fault
                    <select className={styles.selectInline} value={c.faultParty} onChange={(e) => set(type, { faultParty: e.target.value })}>
                      <option value="">Choose</option>
                      <option value="Provider">Provider (their earnings pay)</option>
                      <option value="Platform">Platform (we pay)</option>
                    </select>
                  </label>
                )}
                <label className={styles.stack}><span>Details <span className="muted">(optional)</span></span>
                  <input className={styles.selectInline} maxLength={500} value={c.details} onChange={(e) => set(type, { details: e.target.value })} />
                </label>
              </div>
            )}
          </div>
        )
      })}
    </fieldset>
  )
}
