import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import type { DayHours } from '../../api/applications'
import { providerSettingsApi, type HoursScope, type WeeklyHours } from '../../api/providerSettings'
import { fullWeek, starterWeek, weekProblem } from '../../apply/week'
import { WeekEditor } from '../../apply/WeekEditor'
import { useMe } from '../../auth/useMe'
import { Banner, Checkbox } from '../../components/Form'
import { ErrorState, LoadingState } from '../../components/States'
import { settingsKey } from '../queryKeys'
import { SettingsFrame } from './SettingsFrame'
import { useSettingsSave, type SettingsSave } from './useSettingsSave'

/**
 * Weekly hours after approval (P-18 → P-07). Individual workers and company admins set the provider's hours; a team
 * member sets their own or follows the company's (D-050).
 */
export function HoursSettingsPage() {
  const me = useMe()
  const scope: HoursScope = me.data?.activeRole === 'CompanyMember' ? 'Self' : 'Provider'
  const save = useSettingsSave(settingsKey.hours(scope), (body: HoursBody, etag: string | null) => providerSettingsApi.saveHours(scope, body, etag))
  const hours = useQuery({ queryKey: settingsKey.hours(scope), queryFn: () => providerSettingsApi.hours(scope), enabled: !!me.data })
  if (hours.isError) return <ErrorState error={hours.error} onRetry={() => void hours.refetch()} />
  if (!hours.data) return <LoadingState />
  return <HoursForm key={hours.data.etag} scope={scope} company={me.data?.activeRole === 'CompanyAdmin'} versioned={hours.data} save={save} />
}

type HoursBody = Parameters<typeof providerSettingsApi.saveHours>[1]

function HoursForm({ scope, company, versioned, save }: {
  scope: HoursScope; company: boolean; versioned: { data: WeeklyHours; etag: string | null }; save: SettingsSave<HoursBody, unknown>
}) {
  const { t, i18n } = useTranslation()
  const saved = versioned.data
  const [week, setWeek] = useState<DayHours[]>(saved.weekly.length ? fullWeek(saved.weekly) : starterWeek)
  const [follow, setFollow] = useState(saved.followsCompanyHours)
  const [problem, setProblem] = useState<string | null>(null)
  const member = scope === 'Self'

  function onSave() {
    if (member && follow) { setProblem(null); save.mutate({ body: { weekly: null, followCompanyHours: true }, etag: versioned.etag }); return }
    const found = weekProblem(week, t, i18n.language)
    setProblem(found)
    if (!found) save.mutate({ body: { weekly: week, followCompanyHours: member ? false : null }, etag: versioned.etag })
  }

  return (
    <SettingsFrame title={t(company ? 'settings.hours.titleCompany' : 'settings.hours.title')} intro={t('settings.hours.intro')}
      save={save} onSave={onSave}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      {member && <Checkbox label={t('settings.hours.followCompany')} checked={follow} onChange={(e) => setFollow(e.target.checked)} />}
      {!(member && follow) && <WeekEditor week={week} onChange={setWeek} />}
    </SettingsFrame>
  )
}
