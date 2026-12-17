import { useQueries, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import type { Application, DayHours, StepBodies, Versioned } from '../api/applications'
import { catalogApi, type ServiceDetail } from '../api/catalog'
import { Banner, Checkbox, SelectField, TextField } from '../components/Form'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatMoney } from '../format/format'
import { localDigits } from '../i18n'
import styles from './Apply.module.css'
import { StepFrame } from './StepFrame'
import { WardPicker } from './WardPicker'
import { fullWeek, starterWeek, weekProblem } from './week'
import { WeekEditor } from './WeekEditor'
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
  const { t } = useTranslation()
  const save = useSaveStep(versioned, 'areas')
  const [wardIds, setWardIds] = useState<Set<number>>(new Set(versioned.data.data.wardIds))
  const [problem, setProblem] = useState(false)

  function build(): StepBodies['areas'] | null {
    setProblem(wardIds.size === 0)
    return wardIds.size === 0 ? null : { wardIds: [...wardIds] }
  }

  return (
    <StepFrame versioned={versioned} step="areas" save={save} title={t('apply.areas.title')} intro={t('apply.areas.intro')} build={build}>
      <WardPicker wardIds={wardIds} onChange={setWardIds} problem={problem} />
    </StepFrame>
  )
}

/** P-07 Weekly hours (30-minute steps, Kathmandu time). Days off are set after approval (step 6.3). */
export function HoursStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t, i18n } = useTranslation()
  const save = useSaveStep(versioned, 'availability')
  const saved = versioned.data.data.weekly
  const [week, setWeek] = useState<DayHours[]>(saved.length ? fullWeek(saved) : starterWeek)
  const [problem, setProblem] = useState<string | null>(null)

  function build(): StepBodies['availability'] | null {
    const found = weekProblem(week, t, i18n.language)
    setProblem(found)
    return found ? null : { weekly: week }
  }

  return (
    <StepFrame versioned={versioned} step="availability" save={save} title={t('apply.hours.title')} intro={t('apply.hours.intro')} build={build}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <WeekEditor week={week} onChange={setWeek} />
    </StepFrame>
  )
}
