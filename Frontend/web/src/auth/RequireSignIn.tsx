import { Navigate, Outlet, useLocation } from 'react-router'
import { useSession } from '../api/session'
import { ErrorState, LoadingState } from '../components/States'
import { useMe } from './useMe'

/** Where to go back to after signing in (passed in navigation state, never in the URL). */
export interface ReturnState {
  from?: string
  reason?: 'bookings' | 'account' | 'booking' | 'quotes'
}

/**
 * Login gate for personal pages (SCREEN_SPECS conventions): signed-out visitors go to A-01 and come back here after
 * sign-in; suspended or closed accounts see only the notice (A-06); new accounts finish their profile first (A-03).
 */
export function RequireSignIn({ reason }: { reason?: ReturnState['reason'] }) {
  const state = useSession()
  const location = useLocation()
  const me = useMe()
  const from = location.pathname + location.search

  if (state.status === 'unknown') return <LoadingState />
  if (state.status === 'signedOut') {
    return <Navigate to="/sign-in" replace state={{ from, reason } satisfies ReturnState} />
  }
  if (me.isPending) return <LoadingState />
  if (me.isError) return <ErrorState error={me.error} onRetry={() => void me.refetch()} />

  const { status, profileComplete } = me.data
  if (status === 'Suspended' || status === 'Deactivated' || status === 'Anonymised') {
    return <Navigate to="/account-status" replace />
  }
  if (!profileComplete) {
    return <Navigate to="/complete-profile" replace state={{ from } satisfies ReturnState} />
  }
  return <Outlet />
}
