import { PageHeader } from '../components/Page'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { AreasSettings } from './AreasSettings'
import { ReasonListsSettings } from './ReasonListsSettings'
import { SystemSettings } from './SystemSettings'

const tabs = [
  { key: 'system', label: 'System settings' },
  { key: 'areas', label: 'Areas' },
  { key: 'reasons', label: 'Reason lists' },
] as const

/** AD-15: timers and limits with history, service areas on / off, and the reason lists staff and users choose from. */
export default function SettingsPage() {
  const list = useListParams()
  const tab = list.get('tab') ?? 'system'
  return (
    <>
      <PageHeader title="Settings" subtitle="Every change asks for a reason and is logged." />
      <div className={styles.tabs} role="tablist" aria-label="Settings">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={tab === t.key} className={tab === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ tab: t.key === 'system' ? null : t.key, list: null })}>{t.label}</button>
        ))}
      </div>
      {tab === 'system' && <SystemSettings />}
      {tab === 'areas' && <AreasSettings />}
      {tab === 'reasons' && <ReasonListsSettings />}
    </>
  )
}
