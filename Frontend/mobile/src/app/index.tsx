import { Redirect } from 'expo-router'
import { useSession } from '../api/session'
import { homeFor } from '../auth/afterSignIn'
import { useMe } from '../auth/useMe'
import { Screen } from '../components/Screen'
import { ErrorState, LoadingState } from '../components/States'

/** Start: decides where the app opens (welcome, finishing the profile, or the home of this app). */
export default function Start() {
  const state = useSession()
  const me = useMe()
  if (state.status === 'unknown') return <Screen><LoadingState /></Screen>
  if (state.status === 'signedOut') return <Redirect href="/welcome" />
  if (me.isError) return <Screen><ErrorState error={me.error} onRetry={() => void me.refetch()} /></Screen>
  if (!me.data) return <Screen><LoadingState /></Screen>
  return <Redirect href={homeFor(me.data)} />
}
