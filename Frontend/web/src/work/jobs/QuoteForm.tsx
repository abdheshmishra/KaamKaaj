import { useTranslation } from 'react-i18next'
import type { QuoteItemType } from '../../api/quotes'
import { Button } from '../../components/Button'
import { SelectField, TextArea, TextField } from '../../components/Form'
import { addDays, formatMoney, nepalToday } from '../../format/format'
import { localDigits } from '../../i18n'
import { blankLine, draftTotals, itemTypes, lineAmount, maxLines, maxValidDays, type LineDraft, type QuoteDraft } from './quoteDraft'
import { VisitTimeFields } from './VisitTimeFields'
import styles from './Jobs.module.css'

/**
 * P-12 quote lines: type, description, quantity, unit and unit price per line, then discount, time needed, how long
 * the price is valid and terms. The totals are a preview — the server works out the final total.
 */
export function QuoteForm({ draft, onChange, problems, visitWindow }: {
  draft: QuoteDraft
  onChange: (next: QuoteDraft) => void
  problems: Record<string, string>
  /** Set when the price must propose a visit time (a quote request): the customer's dates. */
  visitWindow: { min: string; max: string } | null
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const today = nepalToday()
  const totals = draftTotals(draft)
  const setLine = (key: string, change: Partial<LineDraft>) =>
    onChange({ ...draft, lines: draft.lines.map((l) => (l.key === key ? { ...l, ...change } : l)) })

  return (
    <>
      <section aria-labelledby="lines-title">
        <h2 id="lines-title">{t('jobs.quote.lines')}</h2>
        <ol className={styles.lines}>
          {draft.lines.map((line, i) => {
            const amount = lineAmount(line)
            const no = localDigits(i + 1, lang)
            return (
              <li key={line.key} className={styles.line} aria-label={t('jobs.quote.lineNo', { n: no })}>
                <div className={styles.lineWide}>
                  <TextField label={t('jobs.quote.description')} value={line.description} maxLength={200}
                    error={problems[`items[${i}].description`]} onChange={(e) => setLine(line.key, { description: e.target.value })} />
                </div>
                <SelectField label={t('jobs.quote.type')} value={line.itemType}
                  onChange={(e) => setLine(line.key, { itemType: e.target.value as QuoteItemType })}>
                  {itemTypes.map((type) => <option key={type} value={type}>{t(`quoteItem.${type}`)}</option>)}
                </SelectField>
                <TextField label={t('jobs.quote.quantity')} inputMode="decimal" value={line.quantity}
                  error={problems[`items[${i}].quantity`]} onChange={(e) => setLine(line.key, { quantity: e.target.value })} />
                <TextField label={t('jobs.quote.unit')} value={line.unit} maxLength={30} placeholder={t('jobs.quote.unitHint')}
                  onChange={(e) => setLine(line.key, { unit: e.target.value })} />
                <div className={styles.lineWide}>
                  <TextField label={t('jobs.quote.unitPrice')} prefix="Rs." inputMode="decimal" value={line.unitPrice}
                    error={problems[`items[${i}].unitPrice`]} onChange={(e) => setLine(line.key, { unitPrice: e.target.value })} />
                </div>
                <div className={styles.lineFoot}>
                  <span className={styles.lineAmount}>{amount === null ? '—' : formatMoney(amount, lang)}</span>
                  {draft.lines.length > 1 && (
                    <Button variant="secondary" onClick={() => onChange({ ...draft, lines: draft.lines.filter((l) => l.key !== line.key) })}
                      aria-label={t('jobs.quote.removeLine', { n: no })}>{t('jobs.quote.remove')}</Button>
                  )}
                </div>
              </li>
            )
          })}
        </ol>
        {draft.lines.length < maxLines && (
          <p><Button variant="secondary" onClick={() => onChange({ ...draft, lines: [...draft.lines, blankLine()] })}>{t('jobs.quote.addLine')}</Button></p>
        )}
      </section>

      <div className={styles.two}>
        <TextField label={t('jobs.quote.discount')} prefix="Rs." inputMode="decimal" value={draft.discount}
          error={problems.discount} onChange={(e) => onChange({ ...draft, discount: e.target.value })} />
        <TextField label={t('jobs.quote.duration')} placeholder={t('jobs.quote.durationHint')} maxLength={50} value={draft.duration}
          onChange={(e) => onChange({ ...draft, duration: e.target.value })} />
      </div>
      <TextField label={t('jobs.quote.validUntil')} type="date" min={today} max={addDays(today, maxValidDays)} value={draft.validUntil}
        helper={t('jobs.quote.validHelper', { days: localDigits(maxValidDays, lang) })} error={problems.validUntilUtc}
        onChange={(e) => onChange({ ...draft, validUntil: e.target.value })} />
      {visitWindow && (
        <fieldset className={styles.panel}>
          <legend>{t('jobs.visit.title')}</legend>
          <p className={styles.muted}>{t('jobs.visit.helper')}</p>
          <VisitTimeFields value={draft.visit} onChange={(visit) => onChange({ ...draft, visit })} min={visitWindow.min} max={visitWindow.max}
            errors={{ day: problems.proposedSlotStartUtc, end: problems.proposedSlotEndUtc }} />
        </fieldset>
      )}
      <TextArea label={t('jobs.quote.terms')} helper={t('jobs.quote.termsHelper')} maxLength={1000} rows={4} value={draft.terms}
        onChange={(e) => onChange({ ...draft, terms: e.target.value })} />

      <div className={styles.preview} aria-live="polite">
        <p className={styles.muted}>{t('jobs.quote.preview')}</p>
        <ul className={styles.money}>
          {totals.discount > 0 && <li><span>{t('quote.subtotal')}</span><span>{formatMoney(totals.subtotal, lang)}</span></li>}
          {totals.discount > 0 && <li><span>{t('quote.discount')}</span><span>− {formatMoney(totals.discount, lang)}</span></li>}
          <li className={styles.total}><span>{t('quote.total')}</span><span>{formatMoney(Math.max(0, totals.total), lang)}</span></li>
        </ul>
      </div>
    </>
  )
}
