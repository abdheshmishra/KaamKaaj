import type { ReactNode } from 'react'
import { Button } from './Button'
import styles from './DataTable.module.css'

export interface Column<T> {
  key: string
  header: string
  cell: (row: T) => ReactNode
  /** Sort key sent back through `onSort`; columns without one can't be sorted. */
  sortKey?: string
  align?: 'left' | 'right'
  width?: string
}

/**
 * The data table every list uses: sticky header, horizontal scroll inside the table only, optional sorting, rows that
 * open a detail (whole row clickable; Enter works too), and 20 / 50 paging.
 */
export function DataTable<T>({ columns, rows, rowKey, onRowClick, sort, onSort, caption }: {
  columns: Column<T>[]
  rows: T[]
  rowKey: (row: T) => string
  onRowClick?: (row: T) => void
  sort?: { key: string; descending: boolean }
  onSort?: (key: string) => void
  caption: string
}) {
  return (
    <div className={styles.wrap}>
      <table className={styles.table}>
        <caption className="visually-hidden">{caption}</caption>
        <thead>
          <tr>
            {columns.map((c) => {
              const sorted = sort && c.sortKey === sort.key
              return (
                <th key={c.key} scope="col" style={{ width: c.width, textAlign: c.align }}
                  aria-sort={sorted ? (sort.descending ? 'descending' : 'ascending') : undefined}>
                  {c.sortKey && onSort
                    ? <button type="button" className={styles.sort} onClick={() => onSort(c.sortKey!)}>
                        {c.header}<span aria-hidden="true">{sorted ? (sort.descending ? ' ↓' : ' ↑') : ' ↕'}</span>
                      </button>
                    : c.header}
                </th>
              )
            })}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={rowKey(row)} className={onRowClick ? styles.clickable : undefined}
              tabIndex={onRowClick ? 0 : undefined}
              onClick={onRowClick ? () => onRowClick(row) : undefined}
              onKeyDown={onRowClick ? (e) => { if (e.key === 'Enter') onRowClick(row) } : undefined}>
              {columns.map((c) => <td key={c.key} style={{ textAlign: c.align }}>{c.cell(row)}</td>)}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export function Pager({ page, pageSize, total, onPage, onPageSize }: {
  page: number; pageSize: number; total: number; onPage: (page: number) => void; onPageSize: (size: number) => void
}) {
  const pages = Math.max(1, Math.ceil(total / pageSize))
  const first = total === 0 ? 0 : (page - 1) * pageSize + 1
  const last = Math.min(total, page * pageSize)
  return (
    <div className={styles.pager}>
      <span className="muted">{first}–{last} of {total}</span>
      <label className={styles.size}>
        Rows
        <select value={pageSize} onChange={(e) => onPageSize(Number(e.target.value))}>
          <option value={20}>20</option>
          <option value={50}>50</option>
        </select>
      </label>
      <Button small variant="secondary" disabled={page <= 1} onClick={() => onPage(page - 1)}>Previous</Button>
      <span className="num">Page {page} of {pages}</span>
      <Button small variant="secondary" disabled={page >= pages} onClick={() => onPage(page + 1)}>Next</Button>
    </div>
  )
}
