import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { catalog } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { ActiveChip, Chip } from '../components/Chip'
import { SelectField } from '../components/Field'
import { money } from '../components/format'
import { Banner, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { isConflict } from '../components/dialogRules'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { basisLabels, blockerLabels, modeLabels } from './labels'
import styles from './Catalog.module.css'

type Service = Schemas['AdminServiceItem']


/** AD-05: services list by category, with reorder and activate / deactivate. */
export default function ServicesPage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const online = useOnline()
  const [params, setParams] = useSearchParams()
  const categoryId = params.get('categoryId') ?? ''
  const status = params.get('status') ?? ''
  const [name, setName] = useState('')
  const categories = useQuery({ queryKey: ['categories'], queryFn: catalog.categories })
  const list = useQuery({ queryKey: ['services', categoryId, status], queryFn: () => catalog.services(categoryId || undefined, status || undefined) })
  const [order, setOrder] = useState<string[] | null>(null)
  const [orderBusy, setOrderBusy] = useState(false)
  const [orderError, setOrderError] = useState<unknown>(null)
  const [toggling, setToggling] = useState<Service | null>(null)

  const categoryNames = new Map((categories.data?.data.items ?? []).map((c) => [c.categoryPublicId!, c.nameEn ?? '']))
  const all = list.data?.data.items ?? []
  const filtered = name.trim() ? all.filter((s) => `${s.nameEn} ${s.nameNe ?? ''}`.toLowerCase().includes(name.trim().toLowerCase())) : all
  const byId = new Map(all.map((s) => [s.servicePublicId!, s]))
  const shown = order ? order.map((id) => byId.get(id)!).filter(Boolean) : filtered
  const canReorder = !!categoryId && !status && !name.trim()

  function set(key: string, value: string) {
    const next = new URLSearchParams(params)
    if (value) next.set(key, value)
    else next.delete(key)
    setParams(next, { replace: true })
    setOrder(null)
  }

  function move(index: number, by: number) {
    const ids = shown.map((s) => s.servicePublicId!)
    const target = index + by
    if (target < 0 || target >= ids.length) return
    ;[ids[index], ids[target]] = [ids[target], ids[index]]
    setOrder(ids)
  }

  async function saveOrder() {
    if (!order) return
    setOrderBusy(true)
    setOrderError(null)
    try {
      await catalog.reorderServices(categoryId, order, list.data?.etag ?? null)
      setOrder(null)
      showToast('Order saved')
      await queryClient.invalidateQueries({ queryKey: ['services'] })
    } catch (e) {
      setOrderError(e)
    } finally {
      setOrderBusy(false)
    }
  }

  return (
    <>
      <PageHeader title="Services" subtitle="New services start inactive. Price ranges are set under Pricing & commission."
        actions={<Link className={buttonClass()} to={`/catalog/services/new${categoryId ? `?categoryId=${categoryId}` : ''}`}>+ Add service</Link>} />
      <div className={styles.toolbar}>
        <SelectField label="Category" value={categoryId} onChange={(e) => set('categoryId', e.target.value)}>
          <option value="">All categories</option>
          {(categories.data?.data.items ?? []).map((c) => <option key={c.categoryPublicId} value={c.categoryPublicId!}>{c.nameEn}</option>)}
        </SelectField>
        <SelectField label="Status" value={status} onChange={(e) => set('status', e.target.value)}>
          <option value="">Any status</option>
          <option value="active">Active</option>
          <option value="inactive">Inactive</option>
        </SelectField>
        <label style={{ display: 'grid', gap: 4, font: 'var(--font-small)', fontWeight: 600 }}>
          Name
          <input type="search" value={name} onChange={(e) => setName(e.target.value)} placeholder="Filter by name"
            style={{ padding: '9px 12px', border: '1px solid var(--color-border-strong)', borderRadius: 'var(--radius-sm)', minHeight: 42 }} />
        </label>
      </div>
      {!canReorder && all.length > 1 && <p className="muted" style={{ marginTop: -8 }}>Choose one category (no other filters) to change the order.</p>}
      {list.isLoading && <LoadingState rows={8} />}
      {list.error && <ErrorState error={list.error} onRetry={() => list.refetch()} />}
      {list.data && shown.length === 0 && <EmptyState message={all.length ? 'No services match this name.' : 'No services here yet.'} />}
      {order && (
        <div className={styles.orderBar}>
          <span>The order changed.</span>
          <Button small variant="secondary" disabled={orderBusy} onClick={() => { setOrder(null); setOrderError(null) }}>Cancel</Button>
          <Button small busy={orderBusy} disabled={!online} onClick={saveOrder}>Save order</Button>
        </div>
      )}
      {isConflict(orderError)
        ? <Banner tone="warning">Someone else changed these services. <Button small variant="secondary" onClick={() => { setOrder(null); setOrderError(null); void list.refetch() }}>Reload</Button></Banner>
        : <InlineError error={orderError} />}
      {shown.length > 0 && (
        <div className={styles.tableWrap}>
          <table className={styles.table}>
            <caption className="visually-hidden">Services</caption>
            <thead>
              <tr>{canReorder && <th>Order</th>}<th>Service</th>{!categoryId && <th>Category</th>}<th>Booking</th><th>Price range</th><th>Visit fee</th><th>Status</th><th aria-label="Actions" /></tr>
            </thead>
            <tbody>
              {shown.map((s, index) => (
                <tr key={s.servicePublicId}>
                  {canReorder && (
                    <td className={styles.orderCell}>
                      <span className="num">{index + 1}</span>
                      <button type="button" aria-label={`Move ${s.nameEn} up`} disabled={index === 0} onClick={() => move(index, -1)}>↑</button>
                      <button type="button" aria-label={`Move ${s.nameEn} down`} disabled={index === shown.length - 1} onClick={() => move(index, 1)}>↓</button>
                    </td>
                  )}
                  <td><strong>{s.nameEn}</strong><div lang="ne" className="muted" style={{ fontSize: 13 }}>{s.nameNe ?? '—'}</div></td>
                  {!categoryId && <td>{categoryNames.get(s.categoryPublicId ?? '') ?? '—'}</td>}
                  <td>{modeLabels[s.bookingMode ?? ''] ?? s.bookingMode}{s.priceBasis && <div className="muted" style={{ fontSize: 13 }}>{basisLabels[s.priceBasis]}</div>}</td>
                  <td className="num">{s.minPrice != null && s.maxPrice != null ? `${money(s.minPrice)} – ${money(s.maxPrice)}` : <span className="muted">—</span>}</td>
                  <td className="num">{s.visitFee != null ? money(s.visitFee) : <span className="muted">—</span>}</td>
                  <td>
                    <ActiveChip active={s.isActive} />
                    {!s.isActive && (s.activationBlockedBy ?? []).map((b) => <div key={b}><Chip tone="warning">{blockerLabels[b] ?? b}</Chip></div>)}
                  </td>
                  <td className={styles.actions}>
                    <Button small variant="ghost" onClick={() => navigate(`/catalog/services/${s.servicePublicId}`)}>Edit</Button>
                    <Button small variant={s.isActive ? 'ghost' : 'secondary'} disabled={!online || (!s.isActive && (s.activationBlockedBy?.length ?? 0) > 0)}
                      title={!s.isActive && (s.activationBlockedBy?.length ?? 0) > 0 ? 'Complete the service first' : undefined}
                      onClick={() => setToggling(s)}>{s.isActive ? 'Deactivate' : 'Activate'}</Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {toggling && (
        <SensitiveDialog open title={toggling.isActive ? `Deactivate ${toggling.nameEn}?` : `Activate ${toggling.nameEn}?`}
          variant={toggling.isActive ? 'danger' : 'primary'} actionLabel={toggling.isActive ? 'Deactivate service' : 'Activate service'}
          consequence={toggling.isActive
            ? <>Customers can no longer book or request quotes for it. Existing bookings continue.</>
            : <>Customers can book it once providers offer it.</>}
          onClose={() => setToggling(null)} onReload={() => list.refetch()}
          onConfirm={async (reason, key) => {
            const result = await catalog.setServiceActive(toggling.servicePublicId!, !toggling.isActive, reason, toggling.etag ?? null, key)
            showToast(toggling.isActive
              ? `Service deactivated${result.activeBookingsContinuing ? ` — ${result.activeBookingsContinuing} existing bookings continue` : ''}`
              : 'Service activated')
            await queryClient.invalidateQueries({ queryKey: ['services'] })
            await queryClient.invalidateQueries({ queryKey: ['categories'] })
          }} />
      )}
    </>
  )
}
