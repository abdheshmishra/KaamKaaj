import { useQuery } from '@tanstack/react-query'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { accountApi, type GeoArea, type GeoLevel } from '../api/account'
import { SelectField } from '../components/Form'
import { ErrorState } from '../components/States'
import { localDigits } from '../i18n'

export interface AreaPath {
  provinceId?: number
  districtId?: number
  municipalityId?: number
  wardId?: number
}

/**
 * Province → District → Municipality → Ward, listing only areas with open wards (FR-CUS-003). A level with a
 * single choice is picked automatically.
 */
export function AreaPicker({ value, onChange, error, language }: {
  value: AreaPath
  onChange: (value: AreaPath) => void
  error?: string
  language: string
}) {
  const { t } = useTranslation()
  const provinces = useAreas('Province', undefined, language)
  const provinceId = value.provinceId ?? (provinces.data?.length === 1 ? provinces.data[0].id : undefined)
  const districts = useAreas('District', provinceId, language)
  const municipalities = useAreas('Municipality', value.districtId, language)
  const wards = useAreas('Ward', value.municipalityId, language)

  // Auto-pick a level that has exactly one choice, so a single-area launch needs no clicks.
  useEffect(() => {
    if (!value.districtId && districts.data?.length === 1) onChange({ ...value, provinceId, districtId: districts.data[0].id })
    else if (value.districtId && !value.municipalityId && municipalities.data?.length === 1) {
      onChange({ ...value, municipalityId: municipalities.data[0].id })
    }
  }, [value, provinceId, districts.data, municipalities.data, onChange])

  const failed = [provinces, districts, municipalities, wards].find((q) => q.isError)
  if (failed) return <ErrorState error={failed.error} onRetry={() => void failed.refetch()} />

  const number = (n: number) => Intl.NumberFormat(language === 'ne' ? 'ne-NP' : 'en').format(n)
  return (
    <>
      {(provinces.data?.length ?? 0) > 1 && (
        <SelectField label={t('addresses.province')} value={provinceId ?? ''}
          onChange={(e) => onChange({ provinceId: Number(e.target.value) || undefined })}>
          <option value="">{t('addresses.choose')}</option>
          {provinces.data?.map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
        </SelectField>
      )}
      <SelectField label={t('addresses.district')} value={value.districtId ?? ''} disabled={!districts.data}
        onChange={(e) => onChange({ provinceId, districtId: Number(e.target.value) || undefined })}>
        <option value="">{districts.isFetching ? t('state.loading') : t('addresses.choose')}</option>
        {districts.data?.map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
      </SelectField>
      <SelectField label={t('addresses.municipality')} value={value.municipalityId ?? ''} disabled={!municipalities.data}
        onChange={(e) => onChange({ provinceId, districtId: value.districtId, municipalityId: Number(e.target.value) || undefined })}>
        <option value="">{municipalities.isFetching ? t('state.loading') : t('addresses.choose')}</option>
        {municipalities.data?.map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
      </SelectField>
      <SelectField label={t('addresses.ward')} value={value.wardId ?? ''} disabled={!wards.data} error={error}
        onChange={(e) => onChange({ ...value, provinceId, wardId: Number(e.target.value) || undefined })}>
        <option value="">{wards.isFetching ? t('state.loading') : t('addresses.choose')}</option>
        {wards.data?.map((a) => (
          <option key={a.id} value={a.id}>{t('addresses.wardNo', { no: language === 'ne' ? localDigits(a.wardNo ?? 0, 'ne') : number(a.wardNo ?? 0) })}</option>
        ))}
      </SelectField>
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
