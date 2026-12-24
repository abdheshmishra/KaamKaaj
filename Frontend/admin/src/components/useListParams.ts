import { useSearchParams } from 'react-router'

/**
 * Non-personal list filters kept in the address bar (shareable, survive reload); personal search text never goes
 * there (§0: it is sent in a POST body instead).
 */
export function useListParams() {
  const [params, setParams] = useSearchParams()
  const page = Number(params.get('page') ?? 1) || 1
  const pageSize = params.get('pageSize') === '50' ? 50 : 20

  function update(changes: Record<string, string | null | undefined>, resetPage = true) {
    const next = new URLSearchParams(params)
    for (const [key, value] of Object.entries(changes)) {
      if (value === null || value === undefined || value === '') next.delete(key)
      else next.set(key, value)
    }
    if (resetPage) next.delete('page')
    setParams(next, { replace: true })
  }

  return {
    params,
    get: (key: string) => params.get(key) ?? undefined,
    flag: (key: string) => params.get(key) === 'true',
    page,
    pageSize,
    update,
    clear: () => setParams({}, { replace: true }),
    filtered: params.toString() !== '',
  }
}
