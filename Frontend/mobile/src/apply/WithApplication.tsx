import { Redirect } from 'expo-router'
import type { ReactNode } from 'react'
import type { Application, Versioned } from '../api/applications'
import { useMe } from '../auth/useMe'
import { Screen } from '../components/Screen'
import { ErrorState, LoadingState } from '../components/States'
import { mainApplication, useApplication, useMyApplications } from './useApplication'

/** Loads the person's main application (by active role), then shows `render` with it. No application → Work with us. */
export function WithApplication({ render }: { render: (app: Versioned<Application>) => ReactNode }) {
  const me = useMe()
  const mine = useMyApplications()
  const summary = mine.data ? mainApplication(mine.data.items, me.data?.activeRole) : undefined
  const app = useApplication(summary?.applicationId)
  if (mine.isError) return <Screen back><ErrorState error={mine.error} onRetry={() => void mine.refetch()} /></Screen>
  if (mine.isPending || !me.data) return <Screen back><LoadingState /></Screen>
  if (!summary) return <Redirect href="/not-provider" />
  if (app.isError) return <Screen back><ErrorState error={app.error} onRetry={() => void app.refetch()} /></Screen>
  if (app.isPending) return <Screen back><LoadingState /></Screen>
  return <>{render(app.data)}</>
}
