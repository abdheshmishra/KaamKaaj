import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { dateTime } from '../components/format'
import styles from '../components/Screens.module.css'
import { roleLabels } from './labels'

type Item = Schemas['CaseActivity']

/** The case's messages and notes, oldest first; internal notes are tinted and never shown to the parties. */
export function CaseActivityFeed({ items, onOpenFile }: { items: Item[]; onOpenFile?: (fileId: string) => void }) {
  if (items.length === 0) return <p className="muted">No messages yet.</p>
  return (
    <ol className={styles.feed}>
      {items.map((a, i) => (
        <li key={i} className={a.kind === 'InternalNote' ? styles.internal : undefined}>
          <header>
            <span><strong>{a.author ?? roleLabels[a.fromRole ?? ''] ?? a.fromRole}</strong> · {roleLabels[a.fromRole ?? ''] ?? a.fromRole}
              {a.kind === 'InternalNote' && ' · internal note'}</span>
            <span>{dateTime(a.atUtc)}</span>
          </header>
          {a.body && <p>{a.body}</p>}
          {a.fileId && onOpenFile && <Button small variant="ghost" onClick={() => onOpenFile(a.fileId!)}>Open attachment</Button>}
        </li>
      ))}
    </ol>
  )
}
