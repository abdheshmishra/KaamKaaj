import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import type { InspectionOfferStatus, JobRequestStatus, QuoteVersion, QuoteVersionStatus } from '../api/quotes'
import { AppText } from '../components/AppText'
import { StatusChip, type Tone } from '../components/BookingParts'
import { Fact } from '../components/Section'
import { localDigits } from '../i18n'
import { formatDayTime, formatMoney, formatNumber } from '../lib/format'
import { color, space } from '../theme'

const requestTone: Record<JobRequestStatus, Tone> = {
  Open: 'warning', QuotesReceived: 'info', Booked: 'success', Expired: 'neutral', Cancelled: 'neutral',
}
const quoteTone: Record<QuoteVersionStatus, Tone> = {
  Submitted: 'info', Selected: 'info', NotSelected: 'neutral', Approved: 'success', Rejected: 'danger',
  Expired: 'neutral', Superseded: 'neutral', Withdrawn: 'neutral',
}
const offerTone: Record<InspectionOfferStatus, Tone> = {
  Offered: 'info', Selected: 'success', NotSelected: 'neutral', Withdrawn: 'neutral', Expired: 'neutral',
}

/** Status of a quote request, a quote version or an inspection offer, in the customer's words. */
export function RequestChip({ status }: { status: JobRequestStatus }) {
  const { t } = useTranslation()
  return <StatusChip tone={requestTone[status]} label={t(`requestStatus.${status}`)} />
}

export function QuoteChip({ version }: { version: Pick<QuoteVersion, 'status' | 'isExpired'> }) {
  const { t } = useTranslation()
  const status = version.status === 'Submitted' && version.isExpired ? 'Expired' : version.status
  return <StatusChip tone={quoteTone[status]} label={t(`quoteStatus.${status}`)} />
}

export function OfferChip({ status }: { status: InspectionOfferStatus }) {
  const { t } = useTranslation()
  return <StatusChip tone={offerTone[status]} label={t(`offerStatus.${status}`)} />
}

/** One quote version in full: lines, discount, total, duration, validity, terms (C-17 quote view). */
export function QuoteView({ version, previous }: { version: QuoteVersion; previous?: QuoteVersion }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const money = (n: number) => formatMoney(n, lang)
  const changed = (line: QuoteVersion['items'][number]) => previous !== undefined
    && !previous.items.some((p) => p.description === line.description && p.amount === line.amount && p.quantity === line.quantity)
  return (
    <View style={{ gap: space[2] }}>
      {version.items.map((line) => (
        <View key={line.lineNo} style={styles.line}>
          <View style={{ flex: 1, gap: 2 }}>
            <AppText>{line.description}</AppText>
            <AppText variant="small" tone="muted">
              {t(`quoteItem.${line.itemType}`)} · {formatNumber(line.quantity, lang)}{line.unit ? ` ${line.unit}` : ''} × {money(line.unitPrice)}
              {changed(line) ? ` · ${t('quote.changed')}` : ''}
            </AppText>
          </View>
          <AppText>{money(line.amount)}</AppText>
        </View>
      ))}
      {version.discount > 0 && (
        <>
          <View style={styles.sum}><AppText>{t('quote.subtotal')}</AppText><AppText>{money(version.subtotal)}</AppText></View>
          <View style={styles.sum}><AppText>{t('quote.discount')}</AppText><AppText>− {money(version.discount)}</AppText></View>
        </>
      )}
      <View style={[styles.sum, styles.total]}>
        <AppText variant="bodyStrong">{t('quote.total')}</AppText>
        <AppText variant="bodyStrong" testID="quote-total">{money(version.total)}</AppText>
      </View>
      {version.estimatedDuration && <Fact label={t('quote.duration')} value={version.estimatedDuration} />}
      {version.proposedSlotStartUtc && <Fact label={t('quote.proposedTime')} value={formatDayTime(version.proposedSlotStartUtc, lang)} />}
      <Fact label={t('quote.validUntil')}
        value={`${formatDayTime(version.validUntilUtc, lang)}${version.isExpired ? ` · ${t('quoteStatus.Expired')}` : ''}`} />
      {version.termsText && <Fact label={t('quote.terms')} value={version.termsText} />}
    </View>
  )
}

/** Every version, newest first, with who decided and when (FR-QUO-009: approvals are kept). */
export function VersionHistory({ versions, viewer = 'customer' }: { versions: QuoteVersion[]; viewer?: 'customer' | 'provider' }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const sorted = [...versions].sort((a, b) => b.versionNo - a.versionNo)
  return (
    <View style={{ gap: space[2] }} accessibilityLabel={t('quote.history')}>
      <AppText variant="bodyStrong">{t('quote.history')}</AppText>
      {sorted.map((v) => (
        <View key={v.versionNo} style={{ gap: 2 }}>
          <View style={styles.historyTop}>
            <AppText>{t('quote.version', { n: localDigits(v.versionNo, lang) })} · {formatMoney(v.total, lang)}</AppText>
            <QuoteChip version={v} />
          </View>
          <AppText variant="small" tone="muted">{formatDayTime(v.submittedAtUtc, lang)}</AppText>
          {v.decision.decidedAtUtc && (
            <AppText variant="small" tone="muted">
              {t('quote.decided', {
                who: v.decision.decidedByRole === 'Customer' ? t(viewer === 'customer' ? 'timeline.you' : 'jobs.customer') : t('timeline.support'),
                when: formatDayTime(v.decision.decidedAtUtc, lang),
                channel: v.decision.channel === 'Web' ? t('quote.channelWeb') : t('quote.channelApp'),
              })}
            </AppText>
          )}
        </View>
      ))}
    </View>
  )
}

const styles = StyleSheet.create({
  line: { flexDirection: 'row', gap: space[3], paddingVertical: space[2], borderBottomWidth: 1, borderBottomColor: color.border },
  sum: { flexDirection: 'row', justifyContent: 'space-between' },
  total: { paddingTop: space[1] },
  historyTop: { flexDirection: 'row', alignItems: 'center', gap: space[2], flexWrap: 'wrap' },
})
