import { useQueryClient } from '@tanstack/react-query'
import { Suspense, useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { auth } from '../api/endpoints'
import { session } from '../api/session'
import { useMe, usePermissions } from '../auth/useMe'
import { Button } from '../components/Button'
import { LoadingState, OfflineBanner } from '../components/States'
import { Toasts } from '../components/Toasts'
import { TopProgress } from '../components/TopProgress'
import { navigation } from './navigation'
import styles from './AdminShell.module.css'

const roleNames: Record<string, string> = { Admin: 'Administrator', SupportAgent: 'Support agent' }

/** Sidebar (by permission) + top bar with the staff member's name, role and log out (admin specs §0 Shell). */
export function AdminShell() {
  const me = useMe()
  const permissions = usePermissions()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [menuOpen, setMenuOpen] = useState(false)
  const [leaving, setLeaving] = useState(false)

  async function logOut() {
    setLeaving(true)
    try {
      await auth.logout()
    } catch {
      // Signed out here either way; the session ends on the server when its token expires.
    }
    session.signOut()
    queryClient.clear()
    navigate('/sign-in', { replace: true })
  }

  const groups = navigation
    .map((g) => ({ ...g, items: g.items.filter((i) => permissions.has(i.permission)) }))
    .filter((g) => g.items.length > 0)

  return (
    <div className={styles.shell}>
      <TopProgress loading={me.isLoading} />
      <aside className={`${styles.sidebar} ${menuOpen ? styles.open : ''}`} aria-label="Main menu">
        <div className={styles.brand}>
          <span className={styles.mark} aria-hidden="true">W</span>
          <span>Worker Marketplace<small>Admin</small></span>
        </div>
        <nav>
          {groups.map((g) => (
            <div key={g.label} className={styles.group}>
              <p className={styles.groupLabel}>{g.label}</p>
              {g.items.map((i) => (
                <NavLink key={i.to} to={i.to} end={i.to === '/'} onClick={() => setMenuOpen(false)}
                  className={({ isActive }) => `${styles.link} ${isActive ? styles.active : ''}`}>
                  <span className={styles.icon} aria-hidden="true">{i.icon}</span>{i.label}
                </NavLink>
              ))}
            </div>
          ))}
        </nav>
      </aside>
      {menuOpen && <button type="button" className={styles.scrim} aria-label="Close menu" onClick={() => setMenuOpen(false)} />}
      <div className={styles.main}>
        <header className={styles.topbar}>
          <button type="button" className={styles.menuButton} aria-label="Open menu" aria-expanded={menuOpen}
            onClick={() => setMenuOpen(true)}>☰</button>
          <div className={styles.spacer} />
          {me.data && (
            <div className={styles.who}>
              <span className={styles.avatar} aria-hidden="true">{(me.data.fullName ?? '?').charAt(0)}</span>
              <span>
                <strong>{me.data.fullName}</strong>
                <small>{roleNames[me.data.activeRole ?? ''] ?? me.data.activeRole}</small>
              </span>
            </div>
          )}
          <Button variant="secondary" small busy={leaving} onClick={logOut}>Log out</Button>
        </header>
        <OfflineBanner />
        <main className={styles.content} id="content">
          {me.isLoading ? <LoadingState rows={4} /> : (
            <Suspense fallback={<><TopProgress loading /><LoadingState rows={6} /></>}>
              <Outlet />
            </Suspense>
          )}
        </main>
      </div>
      <Toasts />
    </div>
  )
}
