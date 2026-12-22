import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { accountApi } from '../api/account'
import { AppText } from '../components/AppText'
import { SelectField } from '../components/SelectField'
import { localDigits } from '../i18n'
import { space } from '../theme'

const pad = (n: number) => String(n).padStart(2, '0')
/** Birth years offered: this year back 90 years (read once when the app starts). */
const thisYear = new Date().getFullYear()

/**
 * Date of birth as day · month · year lists (no typing a date on a phone keyboard). `value` is "YYYY-MM-DD" or ''.
 * The 18+ check itself is on the server; years end at this year.
 */
export function BirthDateField({ label, helper, value, onChange, error }: {
  label: string; helper?: string; value: string; onChange: (value: string) => void; error?: string
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [y0, m0, d0] = value ? value.split('-').map(Number) : [0, 0, 0]
  const [parts, setParts] = useState({ y: y0, m: m0, d: d0 })
  const daysIn = parts.y && parts.m ? new Date(Date.UTC(parts.y, parts.m, 0)).getUTCDate() : 31
  const month = (m: number) => new Intl.DateTimeFormat(lang === 'ne' ? 'ne-NP' : 'en-GB', { month: 'long', timeZone: 'UTC' })
    .format(new Date(Date.UTC(2024, m - 1, 1)))

  function change(next: { y: number; m: number; d: number }) {
    const max = next.y && next.m ? new Date(Date.UTC(next.y, next.m, 0)).getUTCDate() : 31
    const fixed = { ...next, d: Math.min(next.d, max) }
    setParts(fixed)
    onChange(fixed.y && fixed.m && fixed.d ? `${fixed.y}-${pad(fixed.m)}-${pad(fixed.d)}` : '')
  }

  return (
    <View style={{ gap: space[1] }}>
      <AppText variant="bodyStrong">{label}</AppText>
      {helper && <AppText variant="small" tone="muted">{helper}</AppText>}
      <View style={styles.row}>
        <View style={styles.day}>
          <SelectField label={t('mobile.day')} value={parts.d ? String(parts.d) : undefined} testID="dob-day"
            options={Array.from({ length: daysIn }, (_, i) => ({ value: String(i + 1), label: localDigits(i + 1, lang) }))}
            onChange={(v) => change({ ...parts, d: Number(v) })} />
        </View>
        <View style={styles.month}>
          <SelectField label={t('mobile.month')} value={parts.m ? String(parts.m) : undefined} testID="dob-month"
            options={Array.from({ length: 12 }, (_, i) => ({ value: String(i + 1), label: month(i + 1) }))}
            onChange={(v) => change({ ...parts, m: Number(v) })} />
        </View>
        <View style={styles.year}>
          <SelectField label={t('mobile.year')} value={parts.y ? String(parts.y) : undefined} testID="dob-year"
            options={Array.from({ length: 90 }, (_, i) => thisYear - i).map((y) => ({ value: String(y), label: localDigits(y, lang) }))}
            onChange={(v) => change({ ...parts, y: Number(v) })} />
        </View>
      </View>
      {error && <AppText variant="small" tone="danger">{error}</AppText>}
    </View>
  )
}

/** Issue district from every district in Nepal (not only the open service areas): province first, then district. */
export function DistrictSelect({ value, onChange, error }: { value: number | null; onChange: (id: number | null) => void; error?: string }) {
  const { t, i18n } = useTranslation()
  const [provinceId, setProvinceId] = useState<number | null>(null)
  const provinces = useQuery({
    queryKey: ['areas-all', 'Province', i18n.language], staleTime: 10 * 60_000,
    queryFn: async () => (await accountApi.areas('Province', undefined, true)).items,
  })
  const districts = useQuery({
    queryKey: ['areas-all', 'District', provinceId, i18n.language], enabled: provinceId !== null, staleTime: 10 * 60_000,
    queryFn: async () => (await accountApi.areas('District', provinceId!, true)).items,
  })
  return (
    <>
      <SelectField label={t('apply.documents.province')} value={provinceId ? String(provinceId) : undefined} testID="issue-province"
        placeholder={value && !provinceId ? t('apply.documents.districtSaved') : undefined}
        options={(provinces.data ?? []).map((p) => ({ value: String(p.id), label: p.name }))}
        onChange={(v) => { setProvinceId(Number(v) || null); onChange(null) }} error={provinceId === null ? error : undefined} />
      {provinceId !== null && (
        <SelectField label={t('apply.documents.district')} value={value ? String(value) : undefined} error={error} testID="issue-district"
          placeholder={districts.isFetching ? t('state.loading') : undefined}
          options={(districts.data ?? []).map((d) => ({ value: String(d.id), label: d.name }))}
          onChange={(v) => onChange(Number(v) || null)} />
      )}
    </>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', gap: space[2] },
  day: { flex: 2 },
  month: { flex: 4 },
  year: { flex: 3 },
})
