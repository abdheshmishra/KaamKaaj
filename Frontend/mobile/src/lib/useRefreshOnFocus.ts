import { useFocusEffect } from 'expo-router'
import { useCallback, useRef } from 'react'

/**
 * Re-loads a list when its screen comes back into view (tabs stay mounted, so without this a
 * booking made elsewhere only shows after pull-to-refresh). Skips the first focus: the query
 * has just loaded then. `refetch` from TanStack Query keeps the same identity between renders.
 */
export function useRefreshOnFocus(refetch: () => unknown) {
  const first = useRef(true)
  useFocusEffect(useCallback(() => {
    if (first.current) { first.current = false; return }
    void refetch()
  }, [refetch]))
}
