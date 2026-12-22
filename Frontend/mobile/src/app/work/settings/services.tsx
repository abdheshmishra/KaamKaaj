import { useQueries, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import type { ServicePricing } from '../../../api/catalog'
import { catalogApi } from '../../../api/catalog'
import { providerSettingsApi, type OfferedServices } from '../../../api/providerSettings'
import { yearOptions } from '../../../apply/stepHelpers'
import { useMe } from '../../../auth/useMe'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { Card } from '../../../components/Card'
import { Checkbox } from '../../../components/Checkbox'
import { Screen } from '../../../components/Screen'
import { SelectField } from '../../../components/SelectField'
import { ErrorState, LoadingState } from '../../../components/States'
import { TextField } from '../../../components/TextField'
import { formatMoney, formatNumber } from '../../../lib/format'
import { space } from '../../../theme'
import { settingsKey } from '../../../work/queryKeys'
import { SettingsFrame } from '../../../work/settings/SettingsFrame'
import { useSettingsSave, type SettingsSave } from '../../../work/settings/useSettingsSave'

interface Row extends ServicePricing {
  serviceId: string
  name: string
  categoryName: string
  commissionPercent: number | null
  rate: string
  outOfRange: boolean
  closed: boolean
}

type ServicesBody = Parameters<typeof providerSettingsApi.saveServices>[0]

/** Services and rates after approval (P-18 → P-04, P-05): add or remove services, rates inside the allowed range only. */
export default function ServicesSettings() {
  const services = useQuery({ queryKey: settingsKey.services, queryFn: providerSettingsApi.services })
  const save = useSettingsSave(settingsKey.services, providerSettingsApi.saveServices)
  if (services.isError) return <Screen back><ErrorState error={services.error} onRetry={() => void services.refetch()} /></Screen>
  if (!services.data) return <Screen back><LoadingState /></Screen>
  return <ServicesForm key={services.data.etag} versioned={services.data} save={save} />
}

function ServicesForm({ versioned, save }: { versioned: { data: OfferedServices; etag: string | null }; save: SettingsSave<ServicesBody, unknown> }) {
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
  const individual = useMe().data?.activeRole === 'IndividualWorker'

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

  return (
    <SettingsFrame title={t('settings.services.title')} intro={t('settings.services.intro')} save={save} onSave={onSave}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      {rows.map((r) => (
        <Card key={r.serviceId} style={{ gap: space[2] }} testID={`offered-${r.serviceId}`}>
          <AppText variant="bodyStrong">{r.name}</AppText>
          <AppText variant="small" tone="muted">
            {r.categoryName}{r.commissionPercent !== null ? ` · ${t('settings.services.commission', { n: formatNumber(r.commissionPercent, lang) })}` : ''}
          </AppText>
          {r.closed ? <Banner tone="warning">{t('settings.services.closed')}</Banner>
            : r.bookingMode === 'Quotation' ? <AppText variant="small" tone="muted">{t('apply.rates.byQuote')}</AppText> : (
              <>
                <AppText variant="small" tone="muted">
                  {t(`apply.rates.basis.${r.priceBasis ?? 'Fixed'}`, { unit: r.unitName ?? '' })} · {t('apply.rates.range', { min: money(r.minPrice), max: money(r.maxPrice) })}
                </AppText>
                {r.outOfRange && <Banner tone="warning">{t('settings.services.outOfRange')}</Banner>}
                <TextField label={t('apply.rates.yourRate')} prefix="Rs." keyboardType="decimal-pad" value={r.rate} testID={`rate-${r.serviceId}`}
                  onChangeText={(v) => update(r.serviceId, { rate: v, outOfRange: false })} error={problems[r.serviceId] ?? serverError(r.serviceId)} />
              </>
            )}
          {!r.closed && (
            <Button variant="link" label={t('settings.services.remove', { name: r.name })}
              onPress={() => setRows((all) => all.filter((x) => x.serviceId !== r.serviceId))} />
          )}
        </Card>
      ))}
      {adding ? <AddServices chosen={new Set(rows.map((r) => r.serviceId))} onAdd={(row) => setRows((all) => [...all, row])} />
        : <Button variant="secondary" label={t('settings.services.add')} onPress={() => setAdding(true)} testID="add-services" />}
      {individual && (
        <SelectField label={t('apply.services.years')} value={years || undefined} options={yearOptions(t, lang)} onChange={setYears} testID="years" />
      )}
      <AppText variant="small" tone="muted">{t('settings.services.newBookingsOnly')}</AppText>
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
    <View style={{ gap: space[3] }}>
      <AppText variant="h2">{t('settings.services.addTitle')}</AppText>
      {!anyOpen && <AppText tone="muted">{t('settings.services.allOffered')}</AppText>}
      {categories.data.items.map((c, i) => {
        const open = (lists[i]?.data?.items ?? []).filter((s) => !chosen.has(s.serviceId))
        if (open.length === 0) return null
        return (
          <Card key={c.categoryId} style={{ gap: space[1] }}>
            <AppText variant="bodyStrong">{c.name}</AppText>
            {open.map((s) => (
              <Checkbox key={s.serviceId} checked={false} label={`${s.name} · ${t(`apply.services.mode.${s.bookingMode}`)}`}
                testID={`add-${s.serviceId}`}
                onChange={() => onAdd({ ...s, categoryName: c.name, commissionPercent: null, rate: '', outOfRange: false, closed: false })} />
            ))}
          </Card>
        )
      })}
    </View>
  )
}
