import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { notificationsApi, notificationsKey, type NotificationSide } from '../api/notifications'
import { useSession } from '../api/session'
import { localDigits } from '../i18n'
import styles from './Notifications.module.css'

/** The header bell with the unread count (C-02 / web app bar → C-27). Signed in only; live updates refresh it. */
export function Bell({ side }: { side: NotificationSide }) {
  const { t, i18n } = useTranslation()
  const signedIn = useSession().status === 'signedIn'
  const count = useQuery({
    queryKey: notificationsKey.count(side),
    queryFn: () => notificationsApi.page(side, null, 1),
    enabled: signedIn,
    select: (page) => page.unreadCount,
    refetchInterval: 120_000, // fallback while live updates are down
  })
  if (!signedIn) return null
  const unread = count.data ?? 0
  const shown = unread > 9 ? '9+' : String(unread)
  return (
    <Link
      className={styles.bell}
      to={side === 'provider' ? '/work/notifications' : '/notifications'}
      aria-label={unread > 0 ? t('notifications.bellUnread', { count: unread }) : t('notifications.title')}
    >
      <svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true">
        <path d="M12 3a6 6 0 0 0-6 6v3.6l-1.6 2.7A1 1 0 0 0 5.3 17h13.4a1 1 0 0 0 .9-1.7L18 12.6V9a6 6 0 0 0-6-6Z" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinejoin="round" />
        <path d="M9.5 19.5a2.5 2.5 0 0 0 5 0" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
      </svg>
      {unread > 0 && <span className={styles.badge} aria-hidden="true">{localDigits(shown, i18n.language)}</span>}
    </Link>
  )
}
