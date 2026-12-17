import { useQueries, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { accountApi } from '../api/account'
import { Button } from '../components/Button'
import { Banner, Checkbox, SelectField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { ErrorState, LoadingState } from '../components/States'
import { localDigits } from '../i18n'
import styles from './Apply.module.css'

/**
 * Service areas picker (P-06): district → municipality → wards, with "All wards here" and a running count. Wards come
 * from the areas open now (D-020, D-021); wards already chosen stay chosen even if the admin later closed them.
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
    const next = new Set(wardIds)
    ids.forEach((id) => (on ? next.add(id) : next.delete(id)))
    onChange(next)
  }

  return (
    <>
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
        <Button variant="secondary" onClick={() => onChange(new Set())}>{t('apply.areas.clear')}</Button>
      )}
    </>
  )
}
