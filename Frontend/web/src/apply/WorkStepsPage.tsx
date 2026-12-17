import { useQueries, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { accountApi } from '../api/account'
import type { Application, DayHours, StepBodies, Versioned } from '../api/applications'
import { catalogApi, type ServiceDetail } from '../api/catalog'
import { Button } from '../components/Button'
import { Banner, Checkbox, SelectField, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatMoney } from '../format/format'
import { localDigits } from '../i18n'
import styles from './Apply.module.css'
import { StepFrame } from './StepFrame'
import { useSaveStep } from './useApplication'

/** P-04 Services and experience. Evidence uploads ("Skill checked" needs a separate check anyway) come later (KI-027). */
export function ServicesStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t, i18n } = useTranslation()
  const save = useSaveStep(versioned, 'services')
  const app = versioned.data
  const [chosen, setChosen] = useState<Set<string>>(new Set(app.data.services.map((s) => s.serviceId)))
  const [years, setYears] = useState(app.data.experienceYears?.toString() ?? '')
  const [problem, setProblem] = useState<string | null>(null)
  const categories = useQuery({ queryKey: ['catalog', 'categories', i18n.language], queryFn: catalogApi.categories })
  const services = useQueries({
    queries: (categories.data?.items ?? []).map((c) => ({
      queryKey: ['catalog', 'category', c.categoryId, i18n.language], queryFn: () => catalogApi.categoryServices(c.categoryId),
    })),
  })
  const individual = app.type === 'Individual'

  function toggle(id: string, on: boolean) {
    setChosen((all) => { const next = new Set(all); if (on) next.add(id); else next.delete(id); return next })
  }

  function build(): StepBodies['services'] | null {
    if (chosen.size === 0) { setProblem(t('apply.services.pickOne')); return null }
    if (individual && years === '') { setProblem(t('apply.services.yearsNeeded')); return null }
    setProblem(null)
    return { services: [...chosen].map((serviceId) => ({ serviceId })), experienceYears: years === '' ? null : Number(years), evidence: [] }
  }

  const failed = categories.isError ? categories : services.find((q) => q.isError)
  return (
    <StepFrame versioned={versioned} step="services" save={save} title={t('apply.services.title')} intro={t('apply.services.intro')} build={build}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      {failed ? <ErrorState error={failed.error} onRetry={() => void failed.refetch()} />
        : !categories.data ? <LoadingState />
          : categories.data.items.length === 0 ? <EmptyState message={t('apply.services.none')} />
            : categories.data.items.map((category, i) => (
              <section key={category.categoryId} className={`${styles.section} ${styles.category}`} aria-labelledby={`cat-${category.categoryId}`}>
                <h3 id={`cat-${category.categoryId}`}>{category.name}</h3>
                {services[i]?.isPending ? <LoadingState /> : (
                  <ul className={styles.checks}>
                    {services[i]?.data?.items.map((s) => (
                      <li key={s.serviceId}>
                        <Checkbox checked={chosen.has(s.serviceId)} onChange={(e) => toggle(s.serviceId, e.target.checked)}
                          label={<>{s.name} <span className={styles.tag}>· {t(`apply.services.mode.${s.bookingMode}`)}</span></>} />
                      </li>
                    ))}
                  </ul>
                )}
              </section>
            ))}
      <SelectField label={t(individual ? 'apply.services.years' : 'apply.services.yearsCompany')} value={years}
        onChange={(e) => setYears(e.target.value)}>
        <option value="">{t('addresses.choose')}</option>
        {Array.from({ length: 41 }, (_, n) => (
          <option key={n} value={n}>{t('apply.services.yearsValue', { count: n, n: localDigits(n, i18n.language) })}</option>
        ))}
      </SelectField>
      <p className={styles.muted}>{t('apply.services.skillNote')}</p>
    </StepFrame>
  )
}

/** P-05 Rates within the allowed range (D-011); quote-only services need none. */
export function RatesStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t, i18n } = useTranslation()
  const save = useSaveStep(versioned, 'rates')
  const error = save.error
  const app = versioned.data
  const details = useQueries({
    queries: app.data.services.map((s) => ({
      queryKey: ['catalog', 'service', s.serviceId, i18n.language], queryFn: () => catalogApi.service(s.serviceId),
    })),
  })
  const [rates, setRates] = useState<Record<string, string>>(
    Object.fromEntries(app.data.rates.filter((r) => r.rate !== null).map((r) => [r.serviceId, String(r.rate)])))
  const [problems, setProblems] = useState<Record<string, string>>({})
  const loaded = details.map((d) => d.data).filter(Boolean) as ServiceDetail[]
  const priced = loaded.filter((s) => s.bookingMode !== 'Quotation')
  const money = (n: number | null) => (n === null ? '—' : formatMoney(n, i18n.language))
  const serverError = (serviceId: string) => {
    const index = priced.findIndex((s) => s.serviceId === serviceId)
    const codes = (error as { fieldErrors?: Record<string, string[]> } | null)?.fieldErrors?.[`rates[${index}].rate`]
    return codes?.length ? t(`apply.rates.error.${codes[0]}`, { defaultValue: t('errors.field.INVALID_VALUE') }) : undefined
  }

  function build(): StepBodies['rates'] | null {
    const next: Record<string, string> = {}
    for (const s of priced) {
      const value = Number((rates[s.serviceId] ?? '').replace(/,/g, ''))
      if (!value || value <= 0) next[s.serviceId] = t('errors.field.REQUIRED')
      else if ((s.minPrice !== null && value < s.minPrice) || (s.maxPrice !== null && value > s.maxPrice)) {
        next[s.serviceId] = t('apply.rates.outOfRange', { min: money(s.minPrice), max: money(s.maxPrice) })
      }
    }
    setProblems(next)
    if (Object.keys(next).length) return null
    return { rates: priced.map((s) => ({ serviceId: s.serviceId, rate: Number(rates[s.serviceId].replace(/,/g, '')) })) }
  }

  const failed = details.find((d) => d.isError)
  return (
    <StepFrame versioned={versioned} step="rates" save={save} title={t('apply.rates.title')} intro={t('apply.rates.intro')} build={build}>
      {app.data.services.length === 0 ? <EmptyState message={t('apply.rates.noServices')} />
        : failed ? <ErrorState error={failed.error} onRetry={() => void failed.refetch()} />
          : details.some((d) => d.isPending) ? <LoadingState />
            : (
              <>
                {priced.length === 0 && <Banner tone="info">{t('apply.rates.allQuote')}</Banner>}
                {loaded.map((s) => (
                  <div key={s.serviceId} className={styles.rateRow}>
                    <strong>{s.name}</strong>
                    {s.bookingMode === 'Quotation' ? <p className={styles.muted}>{t('apply.rates.byQuote')}</p> : (
                      <>
                        <p className={styles.muted}>
                          {t(`apply.rates.basis.${s.priceBasis ?? 'Fixed'}`, { unit: s.unitName ?? '' })} · {t('apply.rates.range', { min: money(s.minPrice), max: money(s.maxPrice) })}
                        </p>
                        <TextField label={t('apply.rates.yourRate')} prefix="Rs." inputMode="decimal" value={rates[s.serviceId] ?? ''}
                          onChange={(e) => setRates({ ...rates, [s.serviceId]: e.target.value })}
                          error={problems[s.serviceId] ?? serverError(s.serviceId)} />
                      </>
                    )}
                  </div>
                ))}
              </>
            )}
    </StepFrame>
  )
}

/** P-06 Service areas: wards from the areas open now (D-020, D-021). */
export function AreasStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t, i18n } = useTranslation()
  const save = useSaveStep(versioned, 'areas')
  const [wardIds, setWardIds] = useState<Set<number>>(new Set(versioned.data.data.wardIds))
  const [districtId, setDistrictId] = useState<number | null>(null)
  const [municipalityId, setMunicipalityId] = useState<number | null>(null)
  const [problem, setProblem] = useState(false)
  const lang = i18n.language
  const provinces = useQuery({ queryKey: ['areas', 'Province', null, lang], queryFn: async () => (await accountApi.areas('Province')).items })
  const provinceIds = provinces.data?.map((p) => p.id) ?? []
  const districtLists = useQueries({
    queries: provinceIds.map((id) => ({ queryKey: ['areas', 'District', id, lang], queryFn: async () => (await accountApi.areas('District', id)).items })),
  })
  const districts = districtLists.flatMap((q) => q.data ?? [])
  const municipalities = useQuery({
    queryKey: ['areas', 'Municipality', districtId, lang], enabled: districtId !== null,
    queryFn: async () => (await accountApi.areas('Municipality', districtId!)).items,
  })
  const wards = useQuery({
    queryKey: ['areas', 'Ward', municipalityId, lang], enabled: municipalityId !== null,
    queryFn: async () => (await accountApi.areas('Ward', municipalityId!)).items,
  })
  const n = (value: number) => localDigits(value, lang)
  const allHere = !!wards.data?.length && wards.data.every((w) => wardIds.has(w.id))

  function set(ids: number[], on: boolean) {
    setWardIds((all) => { const next = new Set(all); ids.forEach((id) => (on ? next.add(id) : next.delete(id))); return next })
  }

  function build(): StepBodies['areas'] | null {
    setProblem(wardIds.size === 0)
    return wardIds.size === 0 ? null : { wardIds: [...wardIds] }
  }

  return (
    <StepFrame versioned={versioned} step="areas" save={save} title={t('apply.areas.title')} intro={t('apply.areas.intro')} build={build}>
      <Banner tone={problem ? 'danger' : 'info'}>{t('apply.areas.count', { count: wardIds.size, n: n(wardIds.size) })}</Banner>
      {provinces.isError ? <ErrorState error={provinces.error} onRetry={() => void provinces.refetch()} /> : (
        <div className={styles.row2}>
          <SelectField label={t('addresses.district')} value={districtId ?? ''}
            onChange={(e) => { setDistrictId(Number(e.target.value) || null); setMunicipalityId(null) }}>
            <option value="">{t('addresses.choose')}</option>
            {districts.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
          </SelectField>
          <SelectField label={t('addresses.municipality')} value={municipalityId ?? ''} disabled={!municipalities.data}
            onChange={(e) => setMunicipalityId(Number(e.target.value) || null)}>
            <option value="">{t('addresses.choose')}</option>
            {municipalities.data?.map((m) => <option key={m.id} value={m.id}>{m.name}</option>)}
          </SelectField>
        </div>
      )}
      {municipalityId !== null && (
        <fieldset className={`${styles.section} ${styles.plain}`}>
          <legend className={formStyles.label}>{t('apply.areas.wardsIn', { name: municipalities.data?.find((m) => m.id === municipalityId)?.name ?? '' })}</legend>
          {wards.isPending ? <LoadingState /> : wards.isError ? <ErrorState error={wards.error} onRetry={() => void wards.refetch()} /> : (
            <>
              <Checkbox label={t('apply.areas.allWards')} checked={allHere} onChange={(e) => set(wards.data.map((w) => w.id), e.target.checked)} />
              <ul className={styles.wards}>
                {wards.data.map((w) => (
                  <li key={w.id}>
                    <Checkbox label={t('addresses.wardNo', { no: n(w.wardNo ?? 0) })} checked={wardIds.has(w.id)}
                      onChange={(e) => set([w.id], e.target.checked)} />
                  </li>
                ))}
              </ul>
            </>
          )}
        </fieldset>
      )}
      {wardIds.size > 0 && (
        <Button variant="secondary" onClick={() => setWardIds(new Set())}>{t('apply.areas.clear')}</Button>
      )}
    </StepFrame>
  )
}

const days = [0, 1, 2, 3, 4, 5, 6]
const times = Array.from({ length: 48 }, (_, i) => `${String(Math.floor(i / 2)).padStart(2, '0')}:${i % 2 ? '30' : '00'}`)
/** Sunday–Friday 09:00–17:00, Saturday off: a common Nepal working week to start from. */
const starterWeek: DayHours[] = days.map((d) => ({ dayOfWeek: d, ranges: d === 6 ? [] : [{ start: '09:00', end: '17:00' }] }))

/** P-07 Weekly hours (30-minute steps, Kathmandu time). Days off are set after approval (step 6.3). */
export function HoursStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t, i18n } = useTranslation()
  const save = useSaveStep(versioned, 'availability')
  const saved = versioned.data.data.weekly
  const [week, setWeek] = useState<DayHours[]>(
    saved.length ? days.map((d) => saved.find((s) => s.dayOfWeek === d) ?? { dayOfWeek: d, ranges: [] }) : starterWeek)
  const [problem, setProblem] = useState<string | null>(null)
  const dayName = (d: number) => new Intl.DateTimeFormat(i18n.language === 'ne' ? 'ne-NP' : 'en-GB', { weekday: 'long', timeZone: 'UTC' })
    .format(new Date(Date.UTC(2024, 0, 7 + d))) // 7 Jan 2024 was a Sunday.

  const update = (d: number, ranges: DayHours['ranges']) => setWeek((all) => all.map((x) => (x.dayOfWeek === d ? { ...x, ranges } : x)))

  function build(): StepBodies['availability'] | null {
    if (week.every((d) => d.ranges.length === 0)) { setProblem(t('apply.hours.needOne')); return null }
    for (const d of week) {
      const sorted = [...d.ranges].sort((a, b) => a.start.localeCompare(b.start))
      if (sorted.some((r) => r.end <= r.start)) { setProblem(t('apply.hours.endBeforeStart', { day: dayName(d.dayOfWeek) })); return null }
      if (sorted.some((r, i) => i > 0 && r.start < sorted[i - 1].end)) { setProblem(t('apply.hours.overlap', { day: dayName(d.dayOfWeek) })); return null }
    }
    setProblem(null)
    return { weekly: week }
  }

  const first = week.find((d) => d.ranges.length > 0)
  return (
    <StepFrame versioned={versioned} step="availability" save={save} title={t('apply.hours.title')} intro={t('apply.hours.intro')} build={build}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <div className={styles.section}>
        {week.map((d) => (
          <div key={d.dayOfWeek} className={styles.day}>
            <div className={styles.dayHead}>
              <Checkbox label={<strong>{dayName(d.dayOfWeek)}</strong>} checked={d.ranges.length > 0}
                onChange={(e) => update(d.dayOfWeek, e.target.checked ? [{ start: '09:00', end: '17:00' }] : [])} />
              {d.ranges.length === 0 && <span className={styles.muted}>{t('apply.hours.off')}</span>}
            </div>
            {d.ranges.map((r, i) => (
              <div key={i} className={styles.range}>
                <SelectField label={t('apply.hours.from')} value={r.start}
                  onChange={(e) => update(d.dayOfWeek, d.ranges.map((x, j) => (j === i ? { ...x, start: e.target.value } : x)))}>
                  {times.map((time) => <option key={time} value={time}>{localDigits(time, i18n.language)}</option>)}
                </SelectField>
                <SelectField label={t('apply.hours.to')} value={r.end}
                  onChange={(e) => update(d.dayOfWeek, d.ranges.map((x, j) => (j === i ? { ...x, end: e.target.value } : x)))}>
                  {times.slice(1).map((time) => <option key={time} value={time}>{localDigits(time, i18n.language)}</option>)}
                </SelectField>
                <button type="button" className={formStyles.linkButton}
                  aria-label={t('apply.hours.removeNamed', { day: dayName(d.dayOfWeek) })}
                  onClick={() => update(d.dayOfWeek, d.ranges.filter((_, j) => j !== i))}>{t('photos.remove')}</button>
              </div>
            ))}
            {d.ranges.length > 0 && d.ranges.length < 4 && (
              <button type="button" className={formStyles.linkButton}
                onClick={() => update(d.dayOfWeek, [...d.ranges, { start: '18:00', end: '20:00' }])}>{t('apply.hours.addRange')}</button>
            )}
          </div>
        ))}
      </div>
      {first && (
        <Button variant="secondary" onClick={() => setWeek(week.map((d) => (d.ranges.length ? { ...d, ranges: first.ranges } : d)))}>
          {t('apply.hours.copy', { day: dayName(first.dayOfWeek) })}
        </Button>
      )}
    </StepFrame>
  )
}
