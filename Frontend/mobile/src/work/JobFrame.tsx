import { useLocalSearchParams } from 'expo-router'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import type { ProviderJobDetail } from '../api/work'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Screen } from '../components/Screen'
import { SignedInOnly } from '../components/SignedInOnly'
import { ErrorState, LoadingState } from '../components/States'
import { formatDayTime } from '../lib/format'
import { useWorkJob } from './useWorkJob'

/**
 * Loads the job and frames a step screen: back, title and which job; "not now" when the job has moved on. `footer`
 * gets the job too, for a fixed bottom bar.
 */
export function JobFrame({ title, action, children, footer }: {
  title: string
  /** The allowedActions entry this screen needs (or a test of the job). */
  action: string | ((job: ProviderJobDetail) => boolean)
  children: (job: ProviderJobDetail) => ReactNode
  footer?: (job: ProviderJobDetail) => ReactNode
}) {
  return <SignedInOnly><Frame title={title} action={action} footer={footer}>{children}</Frame></SignedInOnly>
}

function Frame({ title, action, children, footer }: Parameters<typeof JobFrame>[0]) {
  const { t, i18n } = useTranslation()
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  const job = useWorkJob(bookingId, i18n.language)
  if (job.isPending) return <Screen back><LoadingState /></Screen>
  if (job.isError) return <Screen back><ErrorState error={job.error} onRetry={() => void job.refetch()} /></Screen>
  const b = job.data
  const allowed = typeof action === 'string' ? b.allowedActions.includes(action) : action(b)
  return (
    <Screen back title={title} footer={allowed && footer ? footer(b) : undefined}>
      <AppText tone="muted">{b.service.name} · {b.bookingNumber} · {formatDayTime(b.slotStartUtc, i18n.language)}</AppText>
      {allowed ? children(b) : <Banner tone="info">{t('jobs.notNow')}</Banner>}
    </Screen>
  )
}
