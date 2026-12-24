import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { reviews, type Reason, type ReviewFilters } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { Dialog } from '../components/Dialog'
import { date, dateTime, words } from '../components/format'
import { PageHeader } from '../components/Page'
import { SearchForm } from '../components/SearchForm'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { useReasons } from '../components/useReasons'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'

type Item = Schemas['AdminReviewItem']

function Stars({ rating }: { rating?: number | null }) {
  const r = rating ?? 0
  return <span className={styles.stars} aria-label={`${r} out of 5`}>{'★'.repeat(r)}<span className="muted">{'★'.repeat(5 - r)}</span></span>
}

/** AD-18: reviews and provider replies — hide what breaks the rules (the provider's rating is recalculated). */
export default function ReviewsPage() {
  const list = useListParams()
  const [search, setSearch] = useState('')
  const status = list.get('status')
  const filters: ReviewFilters = {
    status, replyStatus: list.get('replyStatus'), rating: list.get('rating') ? Number(list.get('rating')) : undefined,
    from: list.get('from'), to: list.get('to'), page: list.page, pageSize: list.pageSize,
  }
  const result = useQuery({
    queryKey: ['reviews', filters, search],
    queryFn: () => (search ? reviews.search(search, filters) : reviews.list(filters)),
    placeholderData: (p) => p,
  })
  const openId = list.get('open')

  const columns: Column<Item>[] = [
    { key: 'rating', header: 'Rating', cell: (r) => <Stars rating={r.rating} /> },
    { key: 'comment', header: 'Review', cell: (r) => <span>{r.comment ? (r.comment.length > 90 ? `${r.comment.slice(0, 90)}…` : r.comment) : <span className="muted">No comment</span>}</span> },
    { key: 'provider', header: 'Provider', cell: (r) => <div className={styles.stack}><span>{r.provider}</span>{r.member && <span className="muted">{r.member}</span>}</div> },
    { key: 'customer', header: 'By', cell: (r) => r.customer ?? '—' },
    { key: 'status', header: 'Status', cell: (r) => <span><StatusChip status={r.status} />{r.reply?.status && r.reply.status !== 'None' && <> <Chip tone="neutral">Reply {r.reply.status.toLowerCase()}</Chip></>}</span> },
    { key: 'date', header: 'Date', cell: (r) => date(r.createdAtUtc) },
  ]

  const data = result.data
  return (
    <>
      <PageHeader title="Reviews" subtitle="Newest first. Hide reviews or replies that break the review rules; nothing is deleted." />
      <div className={styles.tabs} role="tablist" aria-label="Review status">
        {[{ key: '', label: 'All' }, { key: 'Visible', label: 'Visible' }, { key: 'Hidden', label: 'Hidden' }].map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={(status ?? '') === t.key} className={(status ?? '') === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ status: t.key })}>{t.label}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <label className={styles.inline}>Rating
          <select className={styles.selectInline} value={list.get('rating') ?? ''} onChange={(e) => list.update({ rating: e.target.value })}>
            <option value="">Any</option>
            {[1, 2, 3, 4, 5].map((n) => <option key={n} value={n}>{n} star{n === 1 ? '' : 's'}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Reply
          <select className={styles.selectInline} value={filters.replyStatus ?? ''} onChange={(e) => list.update({ replyStatus: e.target.value })}>
            <option value="">Any</option><option value="None">No reply</option><option value="Visible">Reply visible</option><option value="Hidden">Reply hidden</option>
          </select>
        </label>
        <label className={styles.inline}>From <input type="date" value={filters.from ?? ''} onChange={(e) => list.update({ from: e.target.value })} /></label>
        <label className={styles.inline}>to <input type="date" value={filters.to ?? ''} onChange={(e) => list.update({ to: e.target.value })} /></label>
        <SearchForm placeholder="Words in the review, provider, booking no." label="Search reviews" onSearch={(text) => { setSearch(text); list.update({}) }} />
      </div>

      {result.isLoading && <LoadingState rows={8} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && (list.filtered || search
        ? <EmptyState message="No reviews match these filters." action={<Button variant="secondary" onClick={() => { setSearch(''); list.clear() }}>Clear filters</Button>} />
        : <EmptyState title="No reviews yet" message="Reviews appear here after customers rate finished jobs." />)}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Reviews" columns={columns} rows={data.items ?? []} rowKey={(r) => r.reviewPublicId!}
            onRowClick={(r) => list.update({ open: r.reviewPublicId! }, false)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
      {openId && <ReviewSheet id={openId} onClose={() => list.update({ open: null }, false)} />}
    </>
  )
}

type Pending = { target: 'review' | 'reply'; hide: boolean } | null

function ReviewSheet({ id, onClose }: { id: string; onClose: () => void }) {
  const online = useOnline()
  const queryClient = useQueryClient()
  const detail = useQuery({ queryKey: ['review', id], queryFn: () => reviews.detail(id) })
  const [pending, setPending] = useState<Pending>(null)
  const hideReasons = useReasons('review-hide', !!pending?.hide)
  const d = detail.data

  async function act(reason: Reason, key: string) {
    if (!pending || !d) return
    if (pending.target === 'review') {
      const result = await reviews.setHidden(id, pending.hide, reason, d.etag ?? null, key)
      const rating = result.providerRating
      showToast(`${pending.hide ? 'Review hidden' : 'Review shown again'}${rating?.count ? ` · provider now ★ ${rating.average?.toFixed(1)} from ${rating.count}` : ''}`)
    } else {
      await reviews.setReplyHidden(id, pending.hide, reason, d.etag ?? null, key)
      showToast(pending.hide ? 'Reply hidden' : 'Reply shown again')
    }
    await queryClient.invalidateQueries({ queryKey: ['reviews'] })
    await detail.refetch()
  }

  const what = pending?.target === 'reply' ? 'reply' : 'review'
  return (
    <>
      <Dialog open={!pending} title="Review" onClose={onClose} wide>
        {detail.isLoading && <LoadingState rows={5} />}
        {detail.error && <ErrorState error={detail.error} onRetry={() => detail.refetch()} />}
        {d && (
          <div className={styles.column}>
            <div className={styles.headerMeta}>
              <Stars rating={d.rating} /> <StatusChip status={d.status} />
              <span className="muted">{dateTime(d.createdAtUtc)} · by {d.customer} · for <Link to={`/people/providers/${d.providerPublicId}`} onClick={onClose}>{d.provider}</Link>{d.member ? ` (${d.member})` : ''}</span>
            </div>
            {d.comment ? <blockquote className={styles.quote}>{d.comment}</blockquote> : <p className="muted">No comment, rating only.</p>}
            {d.hiddenReason && <p className="muted">Hidden because: {words(d.hiddenReason)}</p>}
            <p className="muted">Booking {d.bookingPublicId ? <Link to={`/bookings/${d.bookingPublicId}`} onClick={onClose}>{d.bookingNumber}</Link> : d.bookingNumber}
              {d.providerRating?.count ? ` · provider rating ★ ${d.providerRating.average?.toFixed(1)} from ${d.providerRating.count}` : ''}</p>
            <div className={styles.toolbar}>
              {d.status === 'Visible'
                ? <Button variant="danger" small disabled={!online} onClick={() => setPending({ target: 'review', hide: true })}>Hide review</Button>
                : <Button small disabled={!online} onClick={() => setPending({ target: 'review', hide: false })}>Show review again</Button>}
            </div>
            {d.reply && (
              <section>
                <h3>Provider's reply <StatusChip status={d.reply.status} /></h3>
                <blockquote className={styles.quote}>{d.reply.body}</blockquote>
                {d.reply.hiddenReason && <p className="muted">Hidden because: {words(d.reply.hiddenReason)}</p>}
                <div className={styles.toolbar}>
                  {d.reply.status === 'Visible'
                    ? <Button variant="danger" small disabled={!online} onClick={() => setPending({ target: 'reply', hide: true })}>Hide reply</Button>
                    : <Button small disabled={!online} onClick={() => setPending({ target: 'reply', hide: false })}>Show reply again</Button>}
                </div>
              </section>
            )}
            {(d.moderationHistory?.length ?? 0) > 0 && (
              <section>
                <h3>Moderation history</h3>
                <ol className={styles.timeline}>
                  {d.moderationHistory!.map((h, i) => <li key={i}>{words(h.action)}{h.actor ? ` · ${h.actor}` : ''}{h.reason ? ` · ${words(h.reason)}` : ''}<span>{dateTime(h.atUtc)}{h.note ? ` · “${h.note}”` : ''}</span></li>)}
                </ol>
              </section>
            )}
          </div>
        )}
      </Dialog>
      <SensitiveDialog open={!!pending} title={pending?.hide ? `Hide ${what}` : `Show ${what} again`}
        actionLabel={pending?.hide ? `Hide ${what}` : `Show ${what}`} variant={pending?.hide ? 'danger' : 'primary'}
        reasons={pending?.hide ? hideReasons : undefined}
        consequence={pending?.hide
          ? <>The {what} is hidden from customers{what === 'review' ? " and no longer counts in the provider's rating" : ''}.</>
          : <>The {what} is shown again{what === 'review' ? " and counts in the provider's rating" : ''}.</>}
        onConfirm={act} onClose={() => setPending(null)} onReload={() => detail.refetch()} />
    </>
  )
}
