import { useQuery } from '@tanstack/react-query'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { accountApi, type GeoArea, type GeoLevel } from '../api/account'
import { localDigits } from '../i18n'
import { SelectField } from './SelectField'
import { ErrorState } from './States'

export interface AreaPath {
  provinceId?: number
  districtId?: number
  municipalityId?: number
  wardId?: number
}

/**
 * Province → District → Municipality → Ward, listing only areas with open wards (FR-CUS-003). A level with a single
 * choice is picked automatically (as on the website).
 */
export function AreaPicker({ value, onChange, error }: { value: AreaPath; onChange: (value: AreaPath) => void; error?: string }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const provinces = useAreas('Province', undefined, lang)
  const provinceId = value.provinceId ?? (provinces.data?.length === 1 ? provinces.data[0].id : undefined)
  const districts = useAreas('District', provinceId, lang)
  const municipalities = useAreas('Municipality', value.districtId, lang)
  const wards = useAreas('Ward', value.municipalityId, lang)

  useEffect(() => {
    if (!value.districtId && districts.data?.length === 1) onChange({ ...value, provinceId, districtId: districts.data[0].id })
    else if (value.districtId && !value.municipalityId && municipalities.data?.length === 1) {
      onChange({ ...value, municipalityId: municipalities.data[0].id })
    }
  }, [value, provinceId, districts.data, municipalities.data, onChange])

  const failed = [provinces, districts, municipalities, wards].find((q) => q.isError)
  if (failed) return <ErrorState error={failed.error} onRetry={() => void failed.refetch()} />

  const list = (areas: GeoArea[] | undefined) => (areas ?? []).map((a) => ({ value: String(a.id), label: a.name }))
  const pick = (v: string) => Number(v) || undefined
  return (
    <>
      {(provinces.data?.length ?? 0) > 1 && (
        <SelectField label={t('addresses.province')} value={provinceId ? String(provinceId) : undefined}
          options={list(provinces.data)} onChange={(v) => onChange({ provinceId: pick(v) })} testID="province" />
      )}
      <SelectField label={t('addresses.district')} value={value.districtId ? String(value.districtId) : undefined}
        options={list(districts.data)} disabled={!districts.data} testID="district"
        placeholder={districts.isFetching ? t('state.loading') : undefined}
        onChange={(v) => onChange({ provinceId, districtId: pick(v) })} />
      <SelectField label={t('addresses.municipality')} value={value.municipalityId ? String(value.municipalityId) : undefined}
        options={list(municipalities.data)} disabled={!municipalities.data} testID="municipality"
        placeholder={municipalities.isFetching ? t('state.loading') : undefined}
        onChange={(v) => onChange({ provinceId, districtId: value.districtId, municipalityId: pick(v) })} />
      <SelectField label={t('addresses.ward')} value={value.wardId ? String(value.wardId) : undefined} error={error}
        options={(wards.data ?? []).map((a) => ({ value: String(a.id), label: t('addresses.wardNo', { no: localDigits(a.wardNo ?? 0, lang) }) }))}
        disabled={!wards.data} testID="ward" placeholder={wards.isFetching ? t('state.loading') : undefined}
        onChange={(v) => onChange({ ...value, provinceId, wardId: pick(v) })} />
    </>
  )
}

function useAreas(level: GeoLevel, parentId: number | undefined, language: string) {
  return useQuery({
    queryKey: ['areas', level, parentId ?? null, language],
    queryFn: async (): Promise<GeoArea[]> => (await accountApi.areas(level, parentId)).items,
    enabled: level === 'Province' || parentId !== undefined,
    staleTime: 10 * 60_000,
  })
}
