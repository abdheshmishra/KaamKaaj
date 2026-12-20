import { useTranslation } from 'react-i18next'
import type { InspectionOfferStatus, JobRequestStatus, QuoteVersion, QuoteVersionStatus } from '../api/quotes'
import chip from '../booking/StatusChip.module.css'
import { formatDayTime } from '../format/dates'
import { formatMoney, formatNumber } from '../format/format'
import { localDigits } from '../i18n'
import styles from './Quotes.module.css'

type Tone = 'warning' | 'info' | 'success' | 'danger' | 'neutral'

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

/** Status of a quote request, a quote version or an inspection offer, in the customer's words (DESIGN_SYSTEM §4). */
export function RequestChip({ status }: { status: JobRequestStatus }) {
  const { t } = useTranslation()
  return <span className={`${chip.chip} ${chip[requestTone[status]]}`}>{t(`requestStatus.${status}`)}</span>
}

export function QuoteChip({ version }: { version: Pick<QuoteVersion, 'status' | 'isExpired'> }) {
  const { t } = useTranslation()
  const status = version.status === 'Submitted' && version.isExpired ? 'Expired' : version.status
  return <span className={`${chip.chip} ${chip[quoteTone[status]]}`}>{t(`quoteStatus.${status}`)}</span>
}

export function OfferChip({ status }: { status: InspectionOfferStatus }) {
  const { t } = useTranslation()
  return <span className={`${chip.chip} ${chip[offerTone[status]]}`}>{t(`offerStatus.${status}`)}</span>
}

/** One quote version in full: lines, subtotals, discount, total, duration, validity, terms (C-17 quote view). */
export function QuoteView({ version, previous }: { version: QuoteVersion; previous?: QuoteVersion }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const money = (n: number) => formatMoney(n, lang)
  const changed = (line: QuoteVersion['items'][number]) => previous !== undefined
    && !previous.items.some((p) => p.description === line.description && p.amount === line.amount && p.quantity === line.quantity)
  return (
    <div>
      <table className={styles.table}>
        <thead>
          <tr>
            <th>{t('quote.item')}</th>
            <th className={styles.num}>{t('quote.qty')}</th>
            <th className={styles.num}>{t('quote.unitPrice')}</th>
            <th className={styles.num}>{t('quote.amount')}</th>
          </tr>
        </thead>
        <tbody>
          {version.items.map((line) => (
            <tr key={line.lineNo}>
              <td>
                {line.description}<br />
                <span className={styles.muted}>{t(`quoteItem.${line.itemType}`)}</span>
                {changed(line) && <> · <span className={styles.tag}>{t('quote.changed')}</span></>}
              </td>
              <td className={styles.num}>{formatNumber(line.quantity, lang)}{line.unit ? ` ${line.unit}` : ''}</td>
              <td className={styles.num}>{money(line.unitPrice)}</td>
              <td className={styles.num}>{money(line.amount)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <ul className={styles.totals}>
        {version.discount > 0 && <li><span>{t('quote.subtotal')}</span><span>{money(version.subtotal)}</span></li>}
        {version.discount > 0 && <li><span>{t('quote.discount')}</span><span>− {money(version.discount)}</span></li>}
        <li className={styles.total}><span>{t('quote.total')}</span><span>{money(version.total)}</span></li>
      </ul>
      <dl className={styles.facts}>
        {version.estimatedDuration && <><dt>{t('quote.duration')}</dt><dd>{version.estimatedDuration}</dd></>}
        {version.proposedSlotStartUtc && <><dt>{t('quote.proposedTime')}</dt><dd>{formatDayTime(version.proposedSlotStartUtc, lang)}</dd></>}
        <dt>{t('quote.validUntil')}</dt>
        <dd>{formatDayTime(version.validUntilUtc, lang)}{version.isExpired ? ` · ${t('quoteStatus.Expired')}` : ''}</dd>
        {version.termsText && <><dt>{t('quote.terms')}</dt><dd style={{ whiteSpace: 'pre-line' }}>{version.termsText}</dd></>}
      </dl>
    </div>
  )
}

/**
 * Every version, newest first, with who decided and when (FR-QUO-009: approvals are kept). The provider sees the
 * customer's decisions as "Customer", the customer sees them as "You".
 */
export function VersionHistory({ versions, viewer = 'customer' }: { versions: QuoteVersion[]; viewer?: 'customer' | 'provider' }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const sorted = [...versions].sort((a, b) => b.versionNo - a.versionNo)
  return (
    <ol className={styles.history} aria-label={t('quote.history')}>
      {sorted.map((v) => (
        <li key={v.versionNo}>
          <strong>{t('quote.version', { n: localDigits(v.versionNo, lang) })}</strong> · {formatMoney(v.total, lang)} ·{' '}
          <QuoteChip version={v} /> · <span className={styles.muted}>{formatDayTime(v.submittedAtUtc, lang)}</span>
          {v.decision.decidedAtUtc && (
            <div className={styles.muted}>
              {t('quote.decided', {
                who: v.decision.decidedByRole === 'Customer' ? t(viewer === 'customer' ? 'timeline.you' : 'jobs.customer') : t('timeline.support'),
                when: formatDayTime(v.decision.decidedAtUtc, lang),
                channel: v.decision.channel === 'Web' ? t('quote.channelWeb') : t('quote.channelApp'),
              })}
            </div>
          )}
        </li>
      ))}
    </ol>
  )
}
