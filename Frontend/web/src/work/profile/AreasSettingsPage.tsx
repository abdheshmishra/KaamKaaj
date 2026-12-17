import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { providerSettingsApi, type ServiceAreas } from '../../api/providerSettings'
import styles from '../../apply/Apply.module.css'
import { WardPicker } from '../../apply/WardPicker'
import { ErrorState, LoadingState } from '../../components/States'
import { localDigits } from '../../i18n'
import { settingsKey } from '../queryKeys'
import { SettingsFrame } from './SettingsFrame'
import { useSettingsSave, type SettingsSave } from './useSettingsSave'

/** Service areas after approval (P-18 → P-06): the wards you take requests from. */
export function AreasSettingsPage() {
  const areas = useQuery({ queryKey: settingsKey.areas, queryFn: providerSettingsApi.areas })
  const save = useSettingsSave(settingsKey.areas, providerSettingsApi.saveAreas)
  if (areas.isError) return <ErrorState error={areas.error} onRetry={() => void areas.refetch()} />
  if (!areas.data) return <LoadingState />
  return <AreasForm key={areas.data.etag} versioned={areas.data} save={save} />
}

function AreasForm({ versioned, save }: { versioned: { data: ServiceAreas; etag: string | null }; save: SettingsSave<number[], unknown> }) {
  const { t, i18n } = useTranslation()
  const saved = versioned.data.items
  const [wardIds, setWardIds] = useState<Set<number>>(new Set(saved.flatMap((m) => m.wards.map((w) => w.wardId))))
  const [problem, setProblem] = useState(false)
  const n = (value: number) => localDigits(value, i18n.language)
  const closed = saved.flatMap((m) => m.wards.filter((w) => !w.isEnabled && wardIds.has(w.wardId)).map((w) => ({ ...w, name: m.municipalityName })))

  function onSave() {
    setProblem(wardIds.size === 0)
    if (wardIds.size > 0) save.mutate({ body: [...wardIds], etag: versioned.etag })
  }

  return (
    <SettingsFrame title={t('settings.areas.title')} intro={t('apply.areas.intro')} save={save} onSave={onSave}>
      {saved.length > 0 && (
        <section className={styles.section} aria-labelledby="current-areas">
          <h2 id="current-areas">{t('settings.areas.current')}</h2>
          <ul className={styles.history}>
            {saved.map((m) => (
              <li key={m.municipalityId}>
                <strong>{m.municipalityName}</strong>{' '}
                <span className={styles.muted}>{t('provider.wards', { list: m.wards.map((w) => n(w.wardNo)).join(', ') })}</span>
              </li>
            ))}
          </ul>
          {closed.length > 0 && <p className={styles.muted}>{t('settings.areas.closedKept', { count: closed.length, n: n(closed.length) })}</p>}
        </section>
      )}
      <WardPicker wardIds={wardIds} onChange={setWardIds} problem={problem} />
    </SettingsFrame>
  )
}
