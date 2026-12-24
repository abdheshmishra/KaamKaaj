import { useIsFetching, useIsMutating } from '@tanstack/react-query'
import { useNavigation } from 'react-router'
import styles from './TopProgress.module.css'

/** A thin moving bar at the top while a page loads, data is fetched or an action is saved. */
export function TopProgress({ loading = false }: { loading?: boolean }) {
  const fetching = useIsFetching()
  const mutating = useIsMutating()
  const navigation = useNavigation()
  const active = loading || fetching > 0 || mutating > 0 || navigation.state !== 'idle'
  if (!active) return null
  return <div className={styles.track} role="progressbar" aria-label="Loading"><div className={styles.bar} /></div>
}
