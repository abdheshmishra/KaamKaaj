import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { ApiError, newIdempotencyKey } from '../api/client'
import { catalog } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { ActiveChip, Chip } from '../components/Chip'
import { SelectField, TextArea, TextField } from '../components/Field'
import { fieldError } from '../components/fieldError'
import { money } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { isConflict } from '../components/dialogRules'
import { ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { basisLabels, blockerLabels, modeLabels } from './labels'
import styles from './Catalog.module.css'

interface Form {
  categoryId: string; nameEn: string; nameNe: string; descriptionEn: string; descriptionNe: string
  whatsIncludedEn: string; whatsIncludedNe: string; bookingMode: string; priceBasis: string
  unitNameEn: string; unitNameNe: string; minHours: string
}

const empty: Form = {
  categoryId: '', nameEn: '', nameNe: '', descriptionEn: '', descriptionNe: '', whatsIncludedEn: '', whatsIncludedNe: '',
  bookingMode: 'FixedPrice', priceBasis: 'Fixed', unitNameEn: '', unitNameNe: '', minHours: '',
}

function fromDetail(d: Schemas['AdminServiceDetail']): Form {
  return {
    categoryId: d.categoryPublicId ?? '', nameEn: d.nameEn ?? '', nameNe: d.nameNe ?? '',
    descriptionEn: d.descriptionEn ?? '', descriptionNe: d.descriptionNe ?? '',
    whatsIncludedEn: d.whatsIncludedEn ?? '', whatsIncludedNe: d.whatsIncludedNe ?? '',
    bookingMode: d.bookingMode ?? 'FixedPrice', priceBasis: d.priceBasis ?? '',
    unitNameEn: d.unitNameEn ?? '', unitNameNe: d.unitNameNe ?? '', minHours: d.minHours != null ? String(d.minHours) : '',
  }
}

function validate(f: Form): Partial<Record<keyof Form, string>> {
  const e: Partial<Record<keyof Form, string>> = {}
  if (!f.categoryId) e.categoryId = 'Choose a category.'
  const en = f.nameEn.trim().length
  if (en < 2 || en > 80) e.nameEn = 'Use 2–80 characters.'
  const ne = f.nameNe.trim().length
  if (ne && (ne < 2 || ne > 80)) e.nameNe = 'Use 2–80 characters.'
  if (f.descriptionEn.length > 500) e.descriptionEn = 'Up to 500 characters.'
  if (f.descriptionNe.length > 500) e.descriptionNe = 'Up to 500 characters.'
  if (f.whatsIncludedEn.length > 1000) e.whatsIncludedEn = 'Up to 1000 characters.'
  if (f.whatsIncludedNe.length > 1000) e.whatsIncludedNe = 'Up to 1000 characters.'
  const needsBasis = f.bookingMode !== 'Quotation'
  if (needsBasis && !f.priceBasis) e.priceBasis = 'Choose how the price is set.'
  if (needsBasis && f.priceBasis === 'PerUnit' && !f.unitNameEn.trim()) e.unitNameEn = 'Name the unit (for example "tap").'
  if (needsBasis && f.priceBasis === 'PerHour') {
    const h = Number(f.minHours)
    if (!f.minHours || !(h > 0 && h <= 24) || Math.round(h * 10) / 10 !== h) e.minHours = 'Enter 0.5–24 hours (one decimal at most).'
  }
  return e
}

/** AD-05 add / edit service. */
export default function ServiceFormPage() {
  const { id } = useParams()
  const [params] = useSearchParams()
  const detail = useQuery({ queryKey: ['service', id], queryFn: () => catalog.service(id!), enabled: !!id })

  if (id && detail.isLoading) return <LoadingState rows={10} />
  if (id && (detail.error || !detail.data)) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  return <ServiceForm key={detail.data?.etag ?? 'new'} id={id} detail={detail.data} onReload={() => detail.refetch()}
    initial={detail.data ? fromDetail(detail.data) : { ...empty, categoryId: params.get('categoryId') ?? '' }} />
}

function ServiceForm({ id, detail: d, initial, onReload }: {
  id?: string; detail?: Schemas['AdminServiceDetail']; initial: Form; onReload: () => void
}) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const online = useOnline()
  const canPrice = useCan('pricing.manage')
  const categories = useQuery({ queryKey: ['categories'], queryFn: catalog.categories })
  const [form, setForm] = useState<Form>(initial)
  const [touched, setTouched] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const [key] = useState(newIdempotencyKey)

  const errors = touched ? validate(form) : {}
  const server = error instanceof ApiError ? error.fieldErrors : undefined
  const err = (field: keyof Form) => errors[field] ?? fieldError(server, field)
  const set = (field: keyof Form) => (e: { target: { value: string } }) => setForm({ ...form, [field]: e.target.value })
  const needsBasis = form.bookingMode !== 'Quotation'

  async function save() {
    setTouched(true)
    if (Object.keys(validate(form)).length > 0) return
    setBusy(true)
    setError(null)
    const body: Schemas['ServiceInput'] = {
      categoryId: form.categoryId, nameEn: form.nameEn.trim(), nameNe: form.nameNe.trim() || null,
      descriptionEn: form.descriptionEn.trim() || null, descriptionNe: form.descriptionNe.trim() || null,
      whatsIncludedEn: form.whatsIncludedEn.trim() || null, whatsIncludedNe: form.whatsIncludedNe.trim() || null,
      bookingMode: form.bookingMode as Schemas['ServiceInput']['bookingMode'],
      priceBasis: needsBasis && form.priceBasis ? form.priceBasis as Schemas['ServiceInput']['priceBasis'] : undefined,
      unitNameEn: needsBasis && form.priceBasis === 'PerUnit' ? form.unitNameEn.trim() : null,
      unitNameNe: needsBasis && form.priceBasis === 'PerUnit' ? form.unitNameNe.trim() || null : null,
      minHours: needsBasis && form.priceBasis === 'PerHour' ? Number(form.minHours) : null,
    }
    try {
      const saved = id ? await catalog.updateService(id, body, d?.etag ?? null) : await catalog.createService(body, key)
      await queryClient.invalidateQueries({ queryKey: ['services'] })
      await queryClient.invalidateQueries({ queryKey: ['categories'] })
      queryClient.setQueryData(['service', saved.servicePublicId], saved)
      showToast(id ? 'Service saved' : 'Service added — it starts inactive')
      navigate(id ? '/catalog/services' : `/catalog/services/${saved.servicePublicId}`, { replace: !id })
    } catch (e) {
      setError(e)
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <p><Link to="/catalog/services">← Services</Link></p>
      <PageHeader title={d ? d.nameEn ?? 'Service' : 'Add service'}
        subtitle={d ? <span style={{ display: 'flex', gap: 8, alignItems: 'center' }}><ActiveChip active={d.isActive} />
          {(d.activationBlockedBy ?? []).map((b) => <Chip key={b} tone="warning">{blockerLabels[b] ?? b}</Chip>)}</span> : 'New services start inactive.'}
        actions={<>
          <Link className="muted" to="/catalog/services">Cancel</Link>
          <Button busy={busy} disabled={!online} onClick={save}>Save</Button>
        </>} />
      {isConflict(error) && <Banner tone="warning">Someone else changed this service. <Button small variant="secondary" onClick={() => { setError(null); onReload() }}>Reload</Button></Banner>}
      {!isConflict(error) && !Object.keys(server ?? {}).length && <InlineError error={error} />}

      <div style={{ display: 'grid', gap: 20 }}>
        <Card title="Basics">
          <div className={styles.formGrid}>
            <SelectField label="Category" value={form.categoryId} onChange={set('categoryId')} error={err('categoryId')}>
              <option value="">Choose a category</option>
              {(categories.data?.data.items ?? []).map((c) => <option key={c.categoryPublicId} value={c.categoryPublicId!}>{c.nameEn}{c.isActive ? '' : ' (inactive)'}</option>)}
            </SelectField>
            <span />
            <TextField label="Name (English)" value={form.nameEn} onChange={set('nameEn')} error={err('nameEn')} maxLength={80} />
            <TextField label="Name (Nepali)" lang="ne" value={form.nameNe} onChange={set('nameNe')} error={err('nameNe')} maxLength={80}
              optional hint="Needed before the service can be activated." />
            <TextArea label="Description (English)" value={form.descriptionEn} onChange={set('descriptionEn')} error={err('descriptionEn')} optional maxLength={500} />
            <TextArea label="Description (Nepali)" lang="ne" value={form.descriptionNe} onChange={set('descriptionNe')} error={err('descriptionNe')} optional maxLength={500} />
            <TextArea label="What's included (English)" value={form.whatsIncludedEn} onChange={set('whatsIncludedEn')} error={err('whatsIncludedEn')} optional maxLength={1000} />
            <TextArea label="What's included (Nepali)" lang="ne" value={form.whatsIncludedNe} onChange={set('whatsIncludedNe')} error={err('whatsIncludedNe')} optional maxLength={1000} />
          </div>
        </Card>

        <Card title="How it is booked">
          <fieldset className={styles.radios}>
            <legend>Booking mode</legend>
            {Object.entries(modeLabels).map(([value, label]) => (
              <label key={value} className={styles.radio}>
                <input type="radio" name="bookingMode" value={value} checked={form.bookingMode === value} onChange={set('bookingMode')} />{label}
              </label>
            ))}
          </fieldset>
          {fieldError(server, 'bookingMode') && <p style={{ color: 'var(--color-danger)', font: 'var(--font-small)' }}>{fieldError(server, 'bookingMode')}</p>}
          {needsBasis && (
            <>
              <fieldset className={styles.radios}>
                <legend>Price basis</legend>
                {Object.entries(basisLabels).map(([value, label]) => (
                  <label key={value} className={styles.radio}>
                    <input type="radio" name="priceBasis" value={value} checked={form.priceBasis === value} onChange={set('priceBasis')} />{label}
                  </label>
                ))}
              </fieldset>
              {err('priceBasis') && <p style={{ color: 'var(--color-danger)', font: 'var(--font-small)' }}>{err('priceBasis')}</p>}
              {form.priceBasis === 'PerUnit' && (
                <div className={styles.twoCol}>
                  <TextField label="Unit name (English)" value={form.unitNameEn} onChange={set('unitNameEn')} error={err('unitNameEn')} maxLength={30} placeholder="tap" />
                  <TextField label="Unit name (Nepali)" lang="ne" value={form.unitNameNe} onChange={set('unitNameNe')} error={err('unitNameNe')} maxLength={30} optional />
                </div>
              )}
              {form.priceBasis === 'PerHour' && (
                <div className={styles.twoCol}>
                  <TextField label="Minimum hours" inputMode="decimal" value={form.minHours} onChange={set('minHours')} error={err('minHours')} />
                </div>
              )}
            </>
          )}
          {d && (
            <p className="muted">
              Price range: {d.minPrice != null && d.maxPrice != null ? `${money(d.minPrice)} – ${money(d.maxPrice)}` : 'not set'}.
              {canPrice && <> <Link to="/catalog/pricing">Change it under Pricing & commission</Link>.</>}
            </p>
          )}
        </Card>
      </div>
    </>
  )
}
