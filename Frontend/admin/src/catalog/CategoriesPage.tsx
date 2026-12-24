import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { ApiError, newIdempotencyKey } from '../api/client'
import { catalog } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { ActiveChip, Chip } from '../components/Chip'
import { Dialog } from '../components/Dialog'
import { TextArea, TextField } from '../components/Field'
import { fieldError } from '../components/fieldError'
import { Banner, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { isConflict } from '../components/dialogRules'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from './Catalog.module.css'

type Category = Schemas['AdminCategory']
type Form = { nameEn: string; nameNe: string; descriptionEn: string; descriptionNe: string }

function validate(form: Form): Partial<Record<keyof Form, string>> {
  const errors: Partial<Record<keyof Form, string>> = {}
  if (form.nameEn.trim().length < 2 || form.nameEn.trim().length > 60) errors.nameEn = 'Use 2–60 characters.'
  if (form.nameNe.trim() && (form.nameNe.trim().length < 2 || form.nameNe.trim().length > 60)) errors.nameNe = 'Use 2–60 characters.'
  if (form.descriptionEn.length > 300) errors.descriptionEn = 'Up to 300 characters.'
  if (form.descriptionNe.length > 300) errors.descriptionNe = 'Up to 300 characters.'
  return errors
}

/** AD-04: categories — add, edit, reorder, activate and deactivate. */
export default function CategoriesPage() {
  const queryClient = useQueryClient()
  const online = useOnline()
  const showCommission = useCan('pricing.manage')
  const list = useQuery({ queryKey: ['categories'], queryFn: catalog.categories })
  const [order, setOrder] = useState<string[] | null>(null)
  const [orderBusy, setOrderBusy] = useState(false)
  const [orderError, setOrderError] = useState<unknown>(null)
  const [editing, setEditing] = useState<Category | 'new' | null>(null)
  const [toggling, setToggling] = useState<Category | null>(null)

  const items = list.data?.data.items ?? []
  const byId = new Map(items.map((c) => [c.categoryPublicId!, c]))
  const shown = order ? order.map((id) => byId.get(id)!).filter(Boolean) : items

  function move(index: number, by: number) {
    const ids = shown.map((c) => c.categoryPublicId!)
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
      await catalog.reorderCategories(order, list.data?.etag ?? null)
      setOrder(null)
      showToast('Order saved')
      await queryClient.invalidateQueries({ queryKey: ['categories'] })
    } catch (e) {
      setOrderError(e)
    } finally {
      setOrderBusy(false)
    }
  }

  return (
    <>
      <PageHeader title="Categories" subtitle="New categories start inactive. Add a Nepali name before activating."
        actions={<Button disabled={!online} onClick={() => setEditing('new')}>+ Add category</Button>} />
      {list.isLoading && <LoadingState rows={8} />}
      {list.error && <ErrorState error={list.error} onRetry={() => list.refetch()} />}
      {list.data && items.length === 0 && <EmptyState title="No categories yet" message="Add the first category to start building the catalog." action={<Button onClick={() => setEditing('new')}>Add category</Button>} />}
      {order && (
        <div className={styles.orderBar}>
          <span>The order changed.</span>
          <Button small variant="secondary" onClick={() => { setOrder(null); setOrderError(null) }} disabled={orderBusy}>Cancel</Button>
          <Button small busy={orderBusy} disabled={!online} onClick={saveOrder}>Save order</Button>
        </div>
      )}
      {isConflict(orderError)
        ? <Banner tone="warning">Someone else changed the categories. <Button small variant="secondary" onClick={() => { setOrder(null); setOrderError(null); void list.refetch() }}>Reload</Button></Banner>
        : <InlineError error={orderError} />}
      {items.length > 0 && (
        <div className={styles.tableWrap}>
          <table className={styles.table}>
            <caption className="visually-hidden">Categories</caption>
            <thead>
              <tr><th>Order</th><th>Name</th><th>Nepali name</th><th>Services</th><th>Status</th>{showCommission && <th>Commission</th>}<th aria-label="Actions" /></tr>
            </thead>
            <tbody>
              {shown.map((c, index) => (
                <tr key={c.categoryPublicId}>
                  <td className={styles.orderCell}>
                    <span className="num">{index + 1}</span>
                    <button type="button" aria-label={`Move ${c.nameEn} up`} disabled={index === 0} onClick={() => move(index, -1)}>↑</button>
                    <button type="button" aria-label={`Move ${c.nameEn} down`} disabled={index === shown.length - 1} onClick={() => move(index, 1)}>↓</button>
                  </td>
                  <td><strong>{c.nameEn}</strong>{(c.warnings ?? []).length > 0 && <div className="muted" style={{ fontSize: 13 }}>{c.warnings!.join(' ')}</div>}</td>
                  <td>{c.nameNe ? <span lang="ne">{c.nameNe}</span> : <Chip tone="warning">Missing</Chip>}</td>
                  <td><Link to={`/catalog/services?categoryId=${c.categoryPublicId}`}>{c.servicesActive} / {c.servicesTotal}</Link></td>
                  <td><ActiveChip active={c.isActive} /></td>
                  {showCommission && <td className="num">{c.commissionPercent != null ? `${c.commissionPercent}%` : '—'}</td>}
                  <td className={styles.actions}>
                    <Button small variant="ghost" disabled={!online} onClick={() => setEditing(c)}>Edit</Button>
                    <Button small variant={c.isActive ? 'ghost' : 'secondary'} disabled={!online || (!c.isActive && !c.nameNe)}
                      title={!c.isActive && !c.nameNe ? 'Add a Nepali name to activate' : undefined}
                      onClick={() => setToggling(c)}>{c.isActive ? 'Deactivate' : 'Activate'}</Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {editing && <CategoryForm category={editing === 'new' ? null : editing} onClose={() => setEditing(null)}
        onSaved={async () => { setEditing(null); showToast('Category saved'); await queryClient.invalidateQueries({ queryKey: ['categories'] }) }} />}
      {toggling && (
        <SensitiveDialog open title={toggling.isActive ? `Deactivate ${toggling.nameEn}?` : `Activate ${toggling.nameEn}?`}
          variant={toggling.isActive ? 'danger' : 'primary'} actionLabel={toggling.isActive ? 'Deactivate category' : 'Activate category'}
          consequence={toggling.isActive
            ? <>No new bookings or quote requests can be made for its services. Existing bookings continue; customers with those bookings are notified.</>
            : <>Its active services can be booked by customers again.</>}
          onClose={() => setToggling(null)} onReload={() => list.refetch()}
          onConfirm={async (reason, key) => {
            const result = await catalog.setCategoryActive(toggling.categoryPublicId!, !toggling.isActive, reason, toggling.etag ?? null, key)
            showToast(toggling.isActive
              ? `Category deactivated${result.activeBookingsContinuing ? ` — ${result.activeBookingsContinuing} existing bookings continue` : ''}`
              : 'Category activated')
            await queryClient.invalidateQueries({ queryKey: ['categories'] })
          }} />
      )}
    </>
  )
}

function CategoryForm({ category, onClose, onSaved }: { category: Category | null; onClose: () => void; onSaved: () => Promise<void> }) {
  const [form, setForm] = useState<Form>({
    nameEn: category?.nameEn ?? '', nameNe: category?.nameNe ?? '',
    descriptionEn: category?.descriptionEn ?? '', descriptionNe: category?.descriptionNe ?? '',
  })
  const [touched, setTouched] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const [key] = useState(newIdempotencyKey)
  const errors = touched ? validate(form) : {}
  const server = error instanceof ApiError ? error.fieldErrors : undefined
  const set = (field: keyof Form) => (e: { target: { value: string } }) => setForm({ ...form, [field]: e.target.value })

  async function save() {
    setTouched(true)
    if (Object.keys(validate(form)).length > 0) return
    setBusy(true)
    setError(null)
    const body = {
      nameEn: form.nameEn.trim(), nameNe: form.nameNe.trim() || null,
      descriptionEn: form.descriptionEn.trim() || null, descriptionNe: form.descriptionNe.trim() || null, iconUploadId: null,
    }
    try {
      if (category) await catalog.updateCategory(category.categoryPublicId!, body, category.etag ?? null)
      else await catalog.createCategory(body, key)
      await onSaved()
    } catch (e) {
      setError(e)
      setBusy(false)
    }
  }

  return (
    <Dialog open wide title={category ? `Edit ${category.nameEn}` : 'Add category'} onClose={onClose} busy={busy}
      footer={<><Button variant="secondary" onClick={onClose} disabled={busy}>Cancel</Button><Button busy={busy} onClick={save}>Save</Button></>}>
      <div className={styles.formGrid}>
        <TextField label="Name (English)" value={form.nameEn} onChange={set('nameEn')} error={errors.nameEn ?? fieldError(server, 'nameEn')} maxLength={60} />
        <TextField label="Name (Nepali)" lang="ne" value={form.nameNe} onChange={set('nameNe')} optional
          hint="Needed before the category can be activated." error={errors.nameNe ?? fieldError(server, 'nameNe')} maxLength={60} />
        <TextArea label="Description (English)" value={form.descriptionEn} onChange={set('descriptionEn')} optional
          error={errors.descriptionEn ?? fieldError(server, 'descriptionEn')} maxLength={300} />
        <TextArea label="Description (Nepali)" lang="ne" value={form.descriptionNe} onChange={set('descriptionNe')} optional
          hint={form.descriptionEn && !form.descriptionNe ? 'Customers using Nepali will see English.' : undefined}
          error={errors.descriptionNe ?? fieldError(server, 'descriptionNe')} maxLength={300} />
      </div>
      <div className={styles.preview} aria-label="Preview">
        <span className={styles.tile}>{(form.nameEn || '?').charAt(0)}</span>
        <span><strong>{form.nameEn || 'Category name'}</strong><br /><span lang="ne" className="muted">{form.nameNe || form.nameEn || 'नाम'}</span></span>
      </div>
      {isConflict(error) ? <Banner tone="warning">Someone else changed this category. Close and reopen it to see the latest version (your text is kept until you close).</Banner> : <InlineError error={Object.keys(server ?? {}).length ? null : error} />}
    </Dialog>
  )
}
