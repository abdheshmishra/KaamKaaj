import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { useSession } from '../api/session'
import { LoadingState, NoAccess } from '../components/States'
import { usePermissions } from './useMe'

/** Signed-out visitors go to sign-in and come back to the same screen afterwards. */
export function RequireSignIn({ children }: { children: ReactNode }) {
  const session = useSession()
  const location = useLocation()
  if (session.status === 'unknown') return <div style={{ padding: 32 }}><LoadingState rows={3} label="Signing you in" /></div>
  if (session.status === 'signedOut') {
    const next = location.pathname + location.search
    return <Navigate to={next === '/' ? '/sign-in' : `/sign-in?next=${encodeURIComponent(next)}`} replace />
  }
  return <>{children}</>
}

/** A screen that needs one permission: without it, the no-access page (never says whether the record exists). */
export function RequirePermission({ permission, children }: { permission: string; children: ReactNode }) {
  const permissions = usePermissions()
  if (!permissions.has(permission)) return <NoAccess />
  return <>{children}</>
}
