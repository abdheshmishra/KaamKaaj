import { useMutation, useQueryClient, type QueryKey } from '@tanstack/react-query'
import { ApiError } from '../../api/client'
import { settingsKey } from '../queryKeys'

/**
 * Saves one settings screen with the version it was loaded at (If-Match). The answer (with its new ETag) replaces the
 * cached copy, so the form reloads from what was saved; the profile is refreshed because its "bookable" reasons may
 * change. If someone saved in between (409 / 412) the latest copy is loaded so the change can be made again on it.
 */
export function useSettingsSave<Body, Result>(key: QueryKey, save: (body: Body, etag: string | null) => Promise<Result>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ body, etag }: { body: Body; etag: string | null }) => save(body, etag),
    onSuccess: (result) => {
      queryClient.setQueryData(key, result)
      void queryClient.invalidateQueries({ queryKey: settingsKey.profile })
    },
    onError: (error) => {
      if (error instanceof ApiError && (error.status === 409 || error.status === 412)) void queryClient.invalidateQueries({ queryKey: key })
    },
  })
}

export type SettingsSave<Body, Result> = ReturnType<typeof useSettingsSave<Body, Result>>
