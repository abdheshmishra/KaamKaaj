import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { providerSettingsApi, type ServiceAreas } from '../../../api/providerSettings'
import { WardPicker } from '../../../apply/WardPicker'
import { AppText } from '../../../components/AppText'
import { Card } from '../../../components/Card'
import { Screen } from '../../../components/Screen'
import { ErrorState, LoadingState } from '../../../components/States'
import { localDigits } from '../../../i18n'
import { space } from '../../../theme'
import { settingsKey } from '../../../work/queryKeys'
import { SettingsFrame } from '../../../work/settings/SettingsFrame'
import { useSettingsSave, type SettingsSave } from '../../../work/settings/useSettingsSave'

/** Service areas after approval (P-18 → P-06): the wards requests come from. */
export default function AreasSettings() {
  const areas = useQuery({ queryKey: settingsKey.areas, queryFn: providerSettingsApi.areas })
  const save = useSettingsSave(settingsKey.areas, providerSettingsApi.saveAreas)
  if (areas.isError) return <Screen back><ErrorState error={areas.error} onRetry={() => void areas.refetch()} /></Screen>
  if (!areas.data) return <Screen back><LoadingState /></Screen>
  return <AreasForm key={areas.data.etag} versioned={areas.data} save={save} />
}

function AreasForm({ versioned, save }: { versioned: { data: ServiceAreas; etag: string | null }; save: SettingsSave<number[], unknown> }) {
  const { t, i18n } = useTranslation()
  const saved = versioned.data.items
  const [wardIds, setWardIds] = useState<Set<number>>(new Set(saved.flatMap((m) => m.wards.map((w) => w.wardId))))
  const [problem, setProblem] = useState(false)
  const n = (value: number) => localDigits(value, i18n.language)
  const closed = saved.flatMap((m) => m.wards.filter((w) => !w.isEnabled && wardIds.has(w.wardId)))

  function onSave() {
    setProblem(wardIds.size === 0)
    if (wardIds.size > 0) save.mutate({ body: [...wardIds], etag: versioned.etag })
  }

  return (
    <SettingsFrame title={t('settings.areas.title')} intro={t('apply.areas.intro')} save={save} onSave={onSave}>
      {saved.length > 0 && (
        <Card style={{ gap: space[2] }}>
          <AppText variant="h2">{t('settings.areas.current')}</AppText>
          {saved.map((m) => (
            <View key={m.municipalityId}>
              <AppText variant="bodyStrong">{m.municipalityName}</AppText>
              <AppText variant="small" tone="muted">{t('provider.wards', { list: m.wards.map((w) => n(w.wardNo)).join(', ') })}</AppText>
            </View>
          ))}
          {closed.length > 0 && <AppText variant="small" tone="warning">{t('settings.areas.closedKept', { count: closed.length, n: n(closed.length) })}</AppText>}
        </Card>
      )}
      <WardPicker wardIds={wardIds} onChange={setWardIds} problem={problem} />
    </SettingsFrame>
  )
}
