import type { Schemas } from '../api/types'
import { DataTable, type Column } from '../components/DataTable'
import { dateTime, money } from '../components/format'
import { Chip } from '../components/Chip'
import { ledgerAccountLabels } from './labels'

type Line = Schemas['LedgerLine']

/** Read-only ledger lines (AD-17 Ledger): never edited; corrections show as reversal lines. */
export function LedgerTable({ lines, caption = 'Ledger entries' }: { lines: Line[]; caption?: string }) {
  if (lines.length === 0) return <p className="muted">No ledger entries yet.</p>
  const columns: Column<Line>[] = [
    { key: 'at', header: 'Posted', cell: (l) => dateTime(l.postedAtUtc) },
    { key: 'account', header: 'Account', cell: (l) => ledgerAccountLabels[l.accountType ?? ''] ?? l.accountType },
    { key: 'what', header: 'Entry', cell: (l) => <>{l.description}{l.isReversal && <> <Chip tone="warning">Reversal</Chip></>}</> },
    { key: 'debit', header: 'Debit', align: 'right', cell: (l) => (l.debit ? money(l.debit) : '') },
    { key: 'credit', header: 'Credit', align: 'right', cell: (l) => (l.credit ? money(l.credit) : '') },
  ]
  return (
    <>
      <DataTable caption={caption} columns={columns} rows={lines} rowKey={(l) => l.entryPublicId!} />
      <p className="muted">Ledger entries are never edited. Corrections are added as reversal entries.</p>
    </>
  )
}

/** Payment company messages for one payment or refund. */
export function TransactionList({ items }: { items: Schemas['TransactionLine'][] }) {
  if (items.length === 0) return <p className="muted">No messages from the payment company.</p>
  return (
    <ol style={{ listStyle: 'none', padding: 0, margin: 0, display: 'grid', gap: 6 }}>
      {items.map((t, i) => (
        <li key={i}><strong>{t.kind}</strong> · {t.status ?? '—'}{t.amount != null ? ` · ${money(t.amount)}` : ''}
          {t.gatewayReference ? <span className="muted"> · ref. {t.gatewayReference}</span> : null}
          <span className="muted"> · {dateTime(t.receivedAtUtc)}</span></li>
      ))}
    </ol>
  )
}
