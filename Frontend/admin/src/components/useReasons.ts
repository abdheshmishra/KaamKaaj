import { useQuery } from '@tanstack/react-query'
import { reasonLists } from '../api/endpoints'
import type { ReasonOption } from './dialogRules'

/** The active reasons of a server-managed list (restriction, admin-cancel, review-hide…), for a dialog's picker. */
export function useReasons(listCode: string, enabled = true): ReasonOption[] {
  const list = useQuery({
    queryKey: ['reason-list', listCode],
    queryFn: () => reasonLists.get(listCode),
    staleTime: 10 * 60_000,
    enabled,
  })
  return (list.data?.items ?? []).map((r) => ({ code: r.code ?? '', label: r.labelEn ?? r.code ?? '' }))
}
