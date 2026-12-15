import { QueryClient } from '@tanstack/react-query'
import { ApiError } from '../api/client'

/** Retries only when the server could not be reached or failed (5xx); a 4xx answer will not change on retry. */
export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: (failureCount, error) =>
          failureCount < 2 && error instanceof ApiError && (error.isNetwork || error.status >= 500),
        refetchOnWindowFocus: false,
        staleTime: 30_000,
      },
      mutations: { retry: false }, // Never repeat money or status changes automatically.
    },
  })
}
