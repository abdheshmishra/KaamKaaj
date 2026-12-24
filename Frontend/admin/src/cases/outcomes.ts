import type { Schemas } from '../api/types'
import { moneyOutcomes } from './labels'

export interface OutcomeChoice { on: boolean; amount: string; faultParty: string; details: string }
export type OutcomeState = Record<string, OutcomeChoice>

export const emptyChoice: OutcomeChoice = { on: false, amount: '', faultParty: '', details: '' }

/** The chosen outcomes as the API takes them, and the first rule broken (same rules as the server's). */
export function outcomesOf(state: OutcomeState, refundable?: number | null): { outcomes: Schemas['CaseOutcomeInput'][]; problem: string | null } {
  const chosen = Object.entries(state).filter(([, c]) => c.on)
  const outcomes = chosen.map(([outcome, c]) => ({
    outcome,
    amount: moneyOutcomes.has(outcome) && outcome !== 'FullRefund' && c.amount ? Number(c.amount) : null,
    faultParty: moneyOutcomes.has(outcome) ? c.faultParty || null : null,
    details: c.details.trim() || null,
  }))
  let problem: string | null = null
  if (outcomes.length === 0) problem = 'Choose at least one outcome.'
  else if (state.NoAction?.on && outcomes.length > 1) problem = "No action can't be combined with other outcomes."
  else if (outcomes.filter((o) => moneyOutcomes.has(o.outcome!)).length > 1) problem = 'Choose at most one money outcome.'
  else {
    for (const o of outcomes) {
      if (!moneyOutcomes.has(o.outcome!)) continue
      if (!o.faultParty) { problem = 'Say who is at fault for the money outcome.'; break }
      if (o.outcome !== 'FullRefund' && (!o.amount || o.amount <= 0 || Math.round(o.amount * 100) !== o.amount * 100)) {
        problem = 'Enter the amount (more than 0, at most 2 decimals).'; break
      }
      if (o.outcome === 'PartialRefund' && refundable != null && o.amount! > refundable) { problem = `A refund can be at most Rs. ${refundable}.`; break }
    }
  }
  return { outcomes, problem }
}
