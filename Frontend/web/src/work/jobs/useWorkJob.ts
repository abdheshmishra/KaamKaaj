import { useQuery } from '@tanstack/react-query'
import { companyApi } from '../../api/company'
import { workApi } from '../../api/work'
import { useMe } from '../../auth/useMe'
import { jobKey } from '../queryKeys'

/**
 * One job as the provider side sees it. A company admin reads it from the company's jobs (they may not do jobs
 * themselves, D-083); workers and members from their own.
 */
export function useWorkJob(bookingId: string, language: string) {
  const me = useMe()
  const role = me.data?.activeRole
  return useQuery({
    queryKey: [...jobKey(bookingId), language],
    queryFn: () => (role === 'CompanyAdmin' ? companyApi.job(bookingId) : workApi.job(bookingId)),
    enabled: role !== undefined,
  })
}
