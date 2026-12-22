import { useQueries, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { accountApi } from '../api/account'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { Checkbox } from '../components/Checkbox'
import { SelectField } from '../components/SelectField'
import { ErrorState, LoadingState } from '../components/States'
import { localDigits } from '../i18n'
import { space } from '../theme'

/**
 * Service areas (P-06): district → municipality → wards, with "All wards here" and a running count. Wards come from
 * the areas open now (D-020, D-021); wards already chosen stay chosen even if the admin later closed them.
 */
export function WardPicker({ wardIds, onChange, problem = false }: {
  wardIds: Set<number>
  onChange: (next: Set<number>) => void
  problem?: boolean
}) {
  const { t, i18n } = useTranslation()
  const [districtId, setDistrictId] = useState<number | null>(null)
  const [municipalityId, setMunicipalityId] = useState<number | null>(null)
  const lang = i18n.language
  const provinces = useQuery({ queryKey: ['areas', 'Province', null, lang], queryFn: async () => (await accountApi.areas('Province')).items })
  const districtLists = useQueries({
    queries: (provinces.data ?? []).map((p) => ({
      queryKey: ['areas', 'District', p.id, lang], queryFn: async () => (await accountApi.areas('District', p.id)).items,
    })),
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
    const next = new Set(wardIds)
    ids.forEach((id) => (on ? next.add(id) : next.delete(id)))
    onChange(next)
  }

  return (
    <>
      <Banner tone={problem ? 'danger' : 'info'}>{t('apply.areas.count', { count: wardIds.size, n: n(wardIds.size) })}</Banner>
      {provinces.isError ? <ErrorState error={provinces.error} onRetry={() => void provinces.refetch()} /> : (
        <>
          <SelectField label={t('addresses.district')} value={districtId ? String(districtId) : undefined} testID="ward-district"
            options={districts.map((d) => ({ value: String(d.id), label: d.name }))}
            onChange={(v) => { setDistrictId(Number(v) || null); setMunicipalityId(null) }} />
          <SelectField label={t('addresses.municipality')} value={municipalityId ? String(municipalityId) : undefined}
            disabled={!municipalities.data} testID="ward-municipality"
            options={(municipalities.data ?? []).map((m) => ({ value: String(m.id), label: m.name }))}
            onChange={(v) => setMunicipalityId(Number(v) || null)} />
        </>
      )}
      {municipalityId !== null && (
        <View style={{ gap: space[1] }}>
          <AppText variant="bodyStrong">{t('apply.areas.wardsIn', { name: municipalities.data?.find((m) => m.id === municipalityId)?.name ?? '' })}</AppText>
          {wards.isPending ? <LoadingState /> : wards.isError ? <ErrorState error={wards.error} onRetry={() => void wards.refetch()} /> : (
            <>
              <Checkbox label={t('apply.areas.allWards')} checked={allHere} onChange={(on) => set(wards.data.map((w) => w.id), on)} />
              <View style={{ flexDirection: 'row', flexWrap: 'wrap' }}>
                {wards.data.map((w) => (
                  <View key={w.id} style={{ width: '50%' }}>
                    <Checkbox label={t('addresses.wardNo', { no: n(w.wardNo ?? 0) })} checked={wardIds.has(w.id)}
                      onChange={(on) => set([w.id], on)} />
                  </View>
                ))}
              </View>
            </>
          )}
        </View>
      )}
      {wardIds.size > 0 && <Button variant="secondary" label={t('apply.areas.clear')} onPress={() => onChange(new Set())} />}
    </>
  )
}
