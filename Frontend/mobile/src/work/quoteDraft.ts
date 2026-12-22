import { newIdempotencyKey } from '../api/client'
import type { TFunction } from 'i18next'
import type { QuoteItemType, QuoteVersion } from '../api/quotes'
import type { QuoteInput } from '../api/work'
import { addDays, nepalDateOf, nepalToday } from '../lib/format'

export const itemTypes: QuoteItemType[] = ['Labour', 'Materials', 'Travel', 'Other']
export const maxLines = 50
/** Server rules (QuoteOptions): a price is valid for 7 days unless the provider says, and at most 30 days. */
export const defaultValidDays = 7
export const maxValidDays = 30

export interface LineDraft { key: string; itemType: QuoteItemType; description: string; quantity: string; unit: string; unitPrice: string }

/** A visit time the provider proposes: a Nepal day and a start and end time ("HH:mm"). */
export interface VisitTime { day: string; start: string; end: string }

export interface QuoteDraft {
  lines: LineDraft[]
  discount: string
  duration: string
  validUntil: string
  terms: string
  visit: VisitTime
}

export const blankLine = (): LineDraft =>
  ({ key: newIdempotencyKey(), itemType: 'Labour', description: '', quantity: '1', unit: '', unitPrice: '' })

const numberText = (n: number) => String(n)

/** A new price, or a change that starts from the version the customer has now. */
export function startDraft(from: QuoteVersion | null, now = Date.now()): QuoteDraft {
  const today = nepalToday(now)
  return {
    lines: from ? from.items.map((l) => ({
      key: newIdempotencyKey(), itemType: l.itemType, description: l.description, quantity: numberText(l.quantity),
      unit: l.unit ?? '', unitPrice: numberText(l.unitPrice),
    })) : [blankLine()],
    discount: from && from.discount > 0 ? numberText(from.discount) : '',
    duration: from?.estimatedDuration ?? '',
    validUntil: addDays(today, defaultValidDays),
    terms: from?.termsText ?? '',
    visit: from?.proposedSlotStartUtc && from.proposedSlotEndUtc
      ? { day: nepalDateOf(from.proposedSlotStartUtc), start: nepalClock(from.proposedSlotStartUtc), end: nepalClock(from.proposedSlotEndUtc) }
      : { day: '', start: '10:00', end: '12:00' },
  }
}

/** The Kathmandu clock time ("HH:mm") of a UTC moment. */
export const nepalClock = (utcIso: string) => new Date(Date.parse(utcIso) + (5 * 60 + 45) * 60_000).toISOString().slice(11, 16)

const round2 = (n: number) => Math.round(n * 100) / 100
const amountOf = (text: string) => (text.trim() === '' ? Number.NaN : Number(text))

/** Line amount for the preview, or null while the numbers aren't filled in. */
export function lineAmount(line: LineDraft): number | null {
  const quantity = amountOf(line.quantity)
  const price = amountOf(line.unitPrice)
  return Number.isFinite(quantity) && Number.isFinite(price) ? round2(quantity * price) : null
}

/** Preview only: the server works out the final total from the lines. */
export function draftTotals(draft: QuoteDraft): { subtotal: number; discount: number; total: number } {
  const subtotal = round2(draft.lines.reduce((sum, l) => sum + (lineAmount(l) ?? 0), 0))
  const discount = Number.isFinite(amountOf(draft.discount)) ? amountOf(draft.discount) : 0
  return { subtotal, discount, total: round2(subtotal - discount) }
}

/** "YYYY-MM-DD" + "HH:mm" in Nepal time as a UTC moment. */
export const nepalMomentUtc = (day: string, time: string) => new Date(`${day}T${time}:00+05:45`).toISOString()

/** Problems with a proposed visit time, keyed day / end. The day must be inside the customer's dates. */
export function visitProblems(visit: VisitTime, t: TFunction, window: { min: string; max: string }, now = Date.now()) {
  const problems: Record<string, string> = {}
  if (!visit.day) problems.day = t('errors.field.REQUIRED')
  else if (visit.day < window.min || visit.day > window.max) problems.day = t('jobs.visit.outsideWindow')
  else if (Date.parse(nepalMomentUtc(visit.day, visit.start)) <= now) problems.day = t('jobs.visit.inPast')
  if (visit.end <= visit.start) problems.end = t('jobs.visit.endAfterStart')
  return problems
}

/** Field problems keyed like the server's (`items[0].description`, `discount`, ...), checked before sending. */
export function draftProblems(draft: QuoteDraft, t: TFunction, visitWindow: { min: string; max: string } | null, now = Date.now()) {
  const problems: Record<string, string> = {}
  const required = t('errors.field.REQUIRED')
  draft.lines.forEach((line, i) => {
    const description = line.description.trim()
    if (!description) problems[`items[${i}].description`] = required
    else if (description.length < 2) problems[`items[${i}].description`] = t('errors.field.MIN_LENGTH')
    const quantity = amountOf(line.quantity)
    if (!(quantity > 0)) problems[`items[${i}].quantity`] = t('jobs.quote.quantityPositive')
    const price = amountOf(line.unitPrice)
    if (line.unitPrice.trim() === '') problems[`items[${i}].unitPrice`] = required
    else if (!(price >= 0)) problems[`items[${i}].unitPrice`] = t('errors.field.INVALID_VALUE')
  })
  const { subtotal, discount } = draftTotals(draft)
  if (draft.discount.trim() !== '' && !(discount >= 0)) problems.discount = t('errors.field.INVALID_VALUE')
  else if (discount > subtotal) problems.discount = t('jobs.quote.discountTooBig')
  const today = nepalToday(now)
  if (!draft.validUntil || draft.validUntil < today || draft.validUntil > addDays(today, maxValidDays)) {
    problems.validUntilUtc = t('jobs.quote.validRange', { days: maxValidDays })
  }
  if (visitWindow) {
    const visit = visitProblems(draft.visit, t, visitWindow, now)
    if (visit.day) problems.proposedSlotStartUtc = visit.day
    if (visit.end) problems.proposedSlotEndUtc = visit.end
  }
  return problems
}

/** What is sent. "Valid until" is the end of that Nepal day, never more than 30 days from now. */
export function draftToInput(draft: QuoteDraft, withVisit: boolean, now = Date.now()): QuoteInput {
  const endOfDay = Date.parse(nepalMomentUtc(draft.validUntil, '23:59'))
  const latest = now + maxValidDays * 86_400_000 - 5 * 60_000
  const text = (s: string) => (s.trim() === '' ? null : s.trim())
  return {
    items: draft.lines.map((l) => ({
      itemType: l.itemType, description: l.description.trim(), quantity: Number(l.quantity), unit: text(l.unit),
      unitPrice: Number(l.unitPrice),
    })),
    discount: draft.discount.trim() === '' ? null : Number(draft.discount),
    estimatedDuration: text(draft.duration),
    validUntilUtc: new Date(Math.min(endOfDay, latest)).toISOString(),
    termsText: text(draft.terms),
    ...(withVisit ? {
      proposedSlotStartUtc: nepalMomentUtc(draft.visit.day, draft.visit.start),
      proposedSlotEndUtc: nepalMomentUtc(draft.visit.day, draft.visit.end),
    } : {}),
  }
}

/** Half-hour clock times for a proposed visit ("00:00" … "23:30"). */
export const halfHours = Array.from({ length: 48 }, (_, i) => `${String(Math.floor(i / 2)).padStart(2, '0')}:${i % 2 ? '30' : '00'}`)
