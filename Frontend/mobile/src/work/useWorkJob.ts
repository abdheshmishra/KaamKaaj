import { useQuery } from '@tanstack/react-query'
import { companyApi } from '../api/company'
import { workApi } from '../api/work'
import { useMe } from '../auth/useMe'
import { jobKey } from './queryKeys'

/**
 * One job as the provider side sees it. A company admin reads it from the company's jobs (they may not do jobs
 * themselves, D-083); workers and members from their own.
 */
/** `live`: look again every 20 seconds while the job is still going (the customer's side moves it on too). */
export function useWorkJob(bookingId: string, language: string, live = false) {
  const me = useMe()
  const role = me.data?.activeRole
  return useQuery({
    queryKey: [...jobKey(bookingId), language],
    queryFn: () => (role === 'CompanyAdmin' ? companyApi.job(bookingId) : workApi.job(bookingId)),
    enabled: role !== undefined,
    refetchInterval: (q) => (live && q.state.data && !['Completed', 'Cancelled', 'Refunded'].includes(q.state.data.status) ? 20_000 : false),
  })
}
