import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import type { QuoteItemType } from '../api/quotes'
import { AppText } from '../components/AppText'
import { Button } from '../components/Button'
import { Card } from '../components/Card'
import { Section } from '../components/Section'
import { SelectField } from '../components/SelectField'
import { TextField } from '../components/TextField'
import { localDigits } from '../i18n'
import { addDays, formatDay, formatMoney, nepalToday } from '../lib/format'
import { color, space } from '../theme'
import { blankLine, draftTotals, halfHours, itemTypes, lineAmount, maxLines, maxValidDays, type LineDraft, type QuoteDraft, type VisitTime } from './quoteDraft'

/** Every day from `min` to `max` (Nepal dates), for a day picker. */
function daysBetween(min: string, max: string, lang: string) {
  const days: { value: string; label: string }[] = []
  for (let d = min; d <= max && days.length < 120; d = addDays(d, 1)) days.push({ value: d, label: formatDay(d, lang) })
  return days
}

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
      <AppText variant="h2">{t('jobs.quote.lines')}</AppText>
      {draft.lines.map((line, i) => {
        const amount = lineAmount(line)
        const no = localDigits(i + 1, lang)
        return (
          <Card key={line.key} style={styles.line} accessibilityLabel={t('jobs.quote.lineNo', { n: no })} testID={`line-${i}`}>
            <AppText variant="small" tone="muted">{t('jobs.quote.lineNo', { n: no })}</AppText>
            <TextField label={t('jobs.quote.description')} value={line.description} maxLength={200} testID={`line-${i}-description`}
              error={problems[`items[${i}].description`]} onChangeText={(description) => setLine(line.key, { description })} />
            <SelectField label={t('jobs.quote.type')} value={line.itemType}
              options={itemTypes.map((type) => ({ value: type, label: t(`quoteItem.${type}`) }))}
              onChange={(itemType) => setLine(line.key, { itemType: itemType as QuoteItemType })} />
            <View style={styles.two}>
              <View style={styles.half}>
                <TextField label={t('jobs.quote.quantity')} keyboardType="decimal-pad" value={line.quantity} testID={`line-${i}-quantity`}
                  error={problems[`items[${i}].quantity`]} onChangeText={(quantity) => setLine(line.key, { quantity })} />
              </View>
              <View style={styles.half}>
                <TextField label={t('jobs.quote.unit')} value={line.unit} maxLength={30} placeholder={t('jobs.quote.unitHint')}
                  onChangeText={(unit) => setLine(line.key, { unit })} />
              </View>
            </View>
            <TextField label={t('jobs.quote.unitPrice')} prefix="Rs." keyboardType="decimal-pad" value={line.unitPrice} testID={`line-${i}-price`}
              error={problems[`items[${i}].unitPrice`]} onChangeText={(unitPrice) => setLine(line.key, { unitPrice })} />
            <View style={styles.lineFoot}>
              <AppText variant="bodyStrong">{amount === null ? '—' : formatMoney(amount, lang)}</AppText>
              {draft.lines.length > 1 && (
                <Button variant="link" label={t('jobs.quote.remove')}
                  onPress={() => onChange({ ...draft, lines: draft.lines.filter((l) => l.key !== line.key) })} />
              )}
            </View>
          </Card>
        )
      })}
      {draft.lines.length < maxLines && (
        <Button variant="secondary" label={t('jobs.quote.addLine')} testID="add-line"
          onPress={() => onChange({ ...draft, lines: [...draft.lines, blankLine()] })} />
      )}

      <TextField label={t('jobs.quote.discount')} prefix="Rs." keyboardType="decimal-pad" value={draft.discount}
        error={problems.discount} onChangeText={(discount) => onChange({ ...draft, discount })} />
      <TextField label={t('jobs.quote.duration')} placeholder={t('jobs.quote.durationHint')} maxLength={50} value={draft.duration}
        onChangeText={(duration) => onChange({ ...draft, duration })} />
      <SelectField label={t('jobs.quote.validUntil')} value={draft.validUntil} error={problems.validUntilUtc}
        options={daysBetween(today, addDays(today, maxValidDays), lang)} onChange={(validUntil) => onChange({ ...draft, validUntil })} />
      <AppText variant="small" tone="muted">{t('jobs.quote.validHelper', { days: localDigits(maxValidDays, lang) })}</AppText>
      {visitWindow && (
        <Section title={t('jobs.visit.title')}>
          <AppText variant="small" tone="muted">{t('jobs.visit.helper')}</AppText>
          <VisitTimeFields value={draft.visit} onChange={(visit) => onChange({ ...draft, visit })} min={visitWindow.min} max={visitWindow.max}
            errors={{ day: problems.proposedSlotStartUtc, end: problems.proposedSlotEndUtc }} />
        </Section>
      )}
      <TextField label={t('jobs.quote.terms')} helper={t('jobs.quote.termsHelper')} multiline maxLength={1000} value={draft.terms}
        onChangeText={(terms) => onChange({ ...draft, terms })} />

      <Card style={styles.preview} accessibilityLiveRegion="polite">
        <AppText variant="small" tone="muted">{t('jobs.quote.preview')}</AppText>
        {totals.discount > 0 && <Row label={t('quote.subtotal')} value={formatMoney(totals.subtotal, lang)} />}
        {totals.discount > 0 && <Row label={t('quote.discount')} value={`− ${formatMoney(totals.discount, lang)}`} />}
        <Row strong label={t('quote.total')} value={formatMoney(Math.max(0, totals.total), lang)} />
      </Card>
    </>
  )
}

function Row({ label, value, strong }: { label: string; value: string; strong?: boolean }) {
  return (
    <View style={styles.row}>
      <AppText variant={strong ? 'bodyStrong' : 'body'}>{label}</AppText>
      <AppText variant={strong ? 'bodyStrong' : 'body'} testID={strong ? 'quote-total' : undefined}>{value}</AppText>
    </View>
  )
}

/** The visit time the provider proposes: a day inside the customer's dates, then a start and end time (Nepal time). */
export function VisitTimeFields({ value, onChange, min, max, errors }: {
  value: VisitTime
  onChange: (next: VisitTime) => void
  min: string
  max: string
  errors: { day?: string; end?: string }
}) {
  const { t, i18n } = useTranslation()
  const hours = halfHours.map((h) => ({ value: h, label: localDigits(h, i18n.language) }))
  return (
    <>
      <SelectField label={t('jobs.visit.day')} value={value.day || undefined} error={errors.day} testID="visit-day"
        options={daysBetween(min, max, i18n.language)} onChange={(day) => onChange({ ...value, day })} />
      <View style={styles.two}>
        <View style={styles.half}>
          <SelectField label={t('jobs.visit.from')} value={value.start} options={hours} onChange={(start) => onChange({ ...value, start })} />
        </View>
        <View style={styles.half}>
          <SelectField label={t('jobs.visit.to')} value={value.end} error={errors.end} options={hours} onChange={(end) => onChange({ ...value, end })} />
        </View>
      </View>
    </>
  )
}

const styles = StyleSheet.create({
  line: { gap: space[3] },
  two: { flexDirection: 'row', gap: space[3] },
  half: { flex: 1 },
  lineFoot: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  preview: { gap: space[2], backgroundColor: color.primarySubtle, borderColor: color.primary },
  row: { flexDirection: 'row', justifyContent: 'space-between' },
})
