import { useQueries, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import type { ServicePricing } from '../../api/catalog'
import { catalogApi } from '../../api/catalog'
import { providerSettingsApi, type OfferedServices } from '../../api/providerSettings'
import styles from '../../apply/Apply.module.css'
import { Button } from '../../components/Button'
import { Banner, Checkbox, SelectField, TextField } from '../../components/Form'
import { ErrorState, LoadingState } from '../../components/States'
import { formatMoney, formatNumber } from '../../format/format'
import { useMe } from '../../auth/useMe'
import { localDigits } from '../../i18n'
import { settingsKey } from '../queryKeys'
import { SettingsFrame } from './SettingsFrame'
import { useSettingsSave, type SettingsSave } from './useSettingsSave'

interface Row extends ServicePricing {
  serviceId: string
  name: string
  categoryName: string
  commissionPercent: number | null
  rate: string
  outOfRange: boolean
  closed: boolean
}

/** Services and rates (P-18 → P-04, P-05 after approval): add or remove services, rates inside the allowed range only. */
export function ServicesSettingsPage() {
  const services = useQuery({ queryKey: settingsKey.services, queryFn: providerSettingsApi.services })
  const save = useSettingsSave(settingsKey.services, providerSettingsApi.saveServices)
  if (services.isError) return <ErrorState error={services.error} onRetry={() => void services.refetch()} />
  if (!services.data) return <LoadingState />
  return <ServicesForm key={services.data.etag} versioned={services.data} save={save} />
}

type ServicesBody = Parameters<typeof providerSettingsApi.saveServices>[0]

function ServicesForm({ versioned, save }: {
  versioned: { data: OfferedServices; etag: string | null }; save: SettingsSave<ServicesBody, unknown>
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const offered = versioned.data
  const [rows, setRows] = useState<Row[]>(() => offered.items.map((s) => ({
    serviceId: s.serviceId, name: s.name, categoryName: s.category.name, commissionPercent: s.category.commissionPercent,
    bookingMode: s.bookingMode, priceBasis: s.priceBasis, minPrice: s.minPrice, maxPrice: s.maxPrice, unitName: s.unitName,
    minHours: s.minHours, rate: s.rate === null ? '' : String(s.rate), outOfRange: s.rateStatus === 'OutOfRange', closed: !s.isActive,
  })))
  const [years, setYears] = useState(offered.experienceYears?.toString() ?? '')
  const [problems, setProblems] = useState<Record<string, string>>({})
  const [problem, setProblem] = useState<string | null>(null)
  const [adding, setAdding] = useState(false)
  const money = (n: number | null) => (n === null ? '—' : formatMoney(n, lang))
  const kept = rows.filter((r) => !r.closed)

  /** Server errors come back per position in the list sent (services[i].rate). */
  const serverError = (serviceId: string) => {
    const index = kept.findIndex((r) => r.serviceId === serviceId)
    const codes = (save.error as { fieldErrors?: Record<string, string[]> } | null)?.fieldErrors?.[`services[${index}].rate`]
    return codes?.length ? t(`apply.rates.error.${codes[0]}`, { defaultValue: t(`errors.field.${codes[0]}`, { defaultValue: t('errors.field.INVALID_VALUE') }) }) : undefined
  }

  function onSave() {
    const next: Record<string, string> = {}
    for (const r of kept) {
      if (r.bookingMode === 'Quotation') continue
      const value = Number(r.rate.replace(/,/g, ''))
      if (!value || value <= 0) next[r.serviceId] = t('errors.field.REQUIRED')
      else if ((r.minPrice !== null && value < r.minPrice) || (r.maxPrice !== null && value > r.maxPrice)) {
        next[r.serviceId] = t('apply.rates.outOfRange', { min: money(r.minPrice), max: money(r.maxPrice) })
      }
    }
    setProblems(next)
    setProblem(kept.length === 0 ? t('apply.services.pickOne') : null)
    if (Object.keys(next).length || kept.length === 0) return
    save.mutate({
      etag: versioned.etag,
      body: {
        services: kept.map((r) => ({ serviceId: r.serviceId, rate: r.bookingMode === 'Quotation' ? null : Number(r.rate.replace(/,/g, '')) })),
        experienceYears: years === '' ? null : Number(years),
      },
    })
  }

  const update = (serviceId: string, change: Partial<Row>) => setRows((all) => all.map((r) => (r.serviceId === serviceId ? { ...r, ...change } : r)))
  const individual = useMe().data?.activeRole === 'IndividualWorker'

  return (
    <SettingsFrame title={t('settings.services.title')} intro={t('settings.services.intro')} save={save} onSave={onSave}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      {rows.map((r) => (
        <div key={r.serviceId} className={styles.rateRow}>
          <strong>{r.name}</strong>
          <p className={styles.muted}>
            {r.categoryName}
            {r.commissionPercent !== null && <> · {t('settings.services.commission', { n: formatNumber(r.commissionPercent, lang) })}</>}
          </p>
          {r.closed ? <Banner tone="warning">{t('settings.services.closed')}</Banner>
            : r.bookingMode === 'Quotation' ? <p className={styles.muted}>{t('apply.rates.byQuote')}</p> : (
              <>
                <p className={styles.muted}>
                  {t(`apply.rates.basis.${r.priceBasis ?? 'Fixed'}`, { unit: r.unitName ?? '' })} · {t('apply.rates.range', { min: money(r.minPrice), max: money(r.maxPrice) })}
                </p>
                {r.outOfRange && <Banner tone="warning">{t('settings.services.outOfRange')}</Banner>}
                <TextField label={t('apply.rates.yourRate')} prefix="Rs." inputMode="decimal" value={r.rate}
                  onChange={(e) => update(r.serviceId, { rate: e.target.value, outOfRange: false })}
                  error={problems[r.serviceId] ?? serverError(r.serviceId)} />
              </>
            )}
          {!r.closed && (
            <Button variant="secondary" onClick={() => setRows((all) => all.filter((x) => x.serviceId !== r.serviceId))}>
              {t('settings.services.remove', { name: r.name })}
            </Button>
          )}
        </div>
      ))}
      {adding ? <AddServices chosen={new Set(rows.map((r) => r.serviceId))} onAdd={(row) => setRows((all) => [...all, row])} />
        : <Button variant="secondary" onClick={() => setAdding(true)}>{t('settings.services.add')}</Button>}
      {individual && (
        <SelectField label={t('apply.services.years')} value={years} onChange={(e) => setYears(e.target.value)}>
          {years === '' && <option value="">{t('addresses.choose')}</option>}
          {Array.from({ length: 41 }, (_, n) => (
            <option key={n} value={n}>{t('apply.services.yearsValue', { count: n, n: localDigits(n, lang) })}</option>
          ))}
        </SelectField>
      )}
      <p className={styles.muted}>{t('settings.services.newBookingsOnly')}</p>
    </SettingsFrame>
  )
}

/** The open catalog by category; ticking a service adds it to the list above, where its rate is set. */
function AddServices({ chosen, onAdd }: { chosen: Set<string>; onAdd: (row: Row) => void }) {
  const { t, i18n } = useTranslation()
  const categories = useQuery({ queryKey: ['catalog', 'categories', i18n.language], queryFn: catalogApi.categories })
  const lists = useQueries({
    queries: (categories.data?.items ?? []).map((c) => ({
      queryKey: ['catalog', 'category', c.categoryId, i18n.language], queryFn: () => catalogApi.categoryServices(c.categoryId),
    })),
  })
  if (categories.isError) return <ErrorState error={categories.error} onRetry={() => void categories.refetch()} />
  if (!categories.data || lists.some((l) => l.isPending)) return <LoadingState />
  const anyOpen = categories.data.items.some((_, i) => (lists[i]?.data?.items ?? []).some((s) => !chosen.has(s.serviceId)))

  return (
    <section className={styles.section} aria-labelledby="add-title">
      <h2 id="add-title">{t('settings.services.addTitle')}</h2>
      {!anyOpen && <p className={styles.muted}>{t('settings.services.allOffered')}</p>}
      {categories.data.items.map((c, i) => {
        const open = (lists[i]?.data?.items ?? []).filter((s) => !chosen.has(s.serviceId))
        if (open.length === 0) return null
        return (
          <div key={c.categoryId} className={styles.category}>
            <h3>{c.name}</h3>
            <ul className={styles.checks}>
              {open.map((s) => (
                <li key={s.serviceId}>
                  <Checkbox checked={false} label={<>{s.name} <span className={styles.tag}>· {t(`apply.services.mode.${s.bookingMode}`)}</span></>}
                    onChange={() => onAdd({
                      ...s, categoryName: c.name, commissionPercent: null, rate: '', outOfRange: false, closed: false,
                    })} />
                </li>
              ))}
            </ul>
          </div>
        )
      })}
    </section>
  )
}
