import { session } from './session'
import type { Schemas } from './types'

export const apiBase = '/api/v1'

/** An error answer from the API (Problem Details with `code` and `traceId`), or a network failure (status 0). */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly traceId: string | null
  readonly fieldErrors: Record<string, string[]>
  readonly details: Record<string, unknown>
  readonly retryAfterSeconds: number | null

  constructor(status: number, code: string, message: string, traceId: string | null,
    fieldErrors: Record<string, string[]> = {}, details: Record<string, unknown> = {}, retryAfterSeconds: number | null = null) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.traceId = traceId
    this.fieldErrors = fieldErrors
    this.details = details
    this.retryAfterSeconds = retryAfterSeconds
  }

  get isNetwork() {
    return this.status === 0
  }
}

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  /** One per user action, reused when retrying that same action (NFR-REL-001). */
  idempotencyKey?: string
  /** The version read with the record (NFR-REL-002); a stale one answers 412. */
  ifMatch?: string | null
  headers?: Record<string, string>
  auth?: boolean
  signal?: AbortSignal
}

export function newIdempotencyKey(): string {
  return crypto.randomUUID()
}

let refreshInFlight: Promise<boolean> | null = null

/** Swaps the refresh cookie for a new access token; calls at the same moment share one refresh (rotation). */
export function refreshSession(): Promise<boolean> {
  refreshInFlight ??= (async () => {
    try {
      const response = await fetch(`${apiBase}/auth/refresh`, { method: 'POST', credentials: 'same-origin' })
      if (response.status >= 500) return false
      if (!response.ok) {
        session.signOut()
        return false
      }
      const tokens = (await response.json()) as Schemas['TokenBundle']
      if (!tokens.accessToken) {
        session.signOut()
        return false
      }
      session.signIn(tokens.accessToken, tokens.accessTokenExpiresAtUtc)
      return true
    } catch {
      return false
    } finally {
      refreshInFlight = null
    }
  })()
  return refreshInFlight
}

/** Page load: the access token lives in memory only, so the session comes back from the refresh cookie. */
export async function restoreSession(
  wait: (ms: number) => Promise<void> = (ms) => new Promise((resolve) => setTimeout(resolve, ms)),
): Promise<void> {
  for (const delay of [1000, 2000, 4000, 8000, null]) {
    if (await refreshSession()) return
    if (session.get().status !== 'unknown') return
    if (delay === null) break
    await wait(delay)
  }
  session.signOut()
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  const headers: Record<string, string> = { Accept: 'application/json', 'Accept-Language': 'en' }
  if (options.body !== undefined) headers['Content-Type'] = 'application/json'
  if (options.idempotencyKey) headers['Idempotency-Key'] = options.idempotencyKey
  if (options.ifMatch) headers['If-Match'] = options.ifMatch
  if (options.headers) Object.assign(headers, options.headers)
  const token = options.auth === false ? null : session.accessToken()
  if (token) headers.Authorization = `Bearer ${token}`
  try {
    return await fetch(`${apiBase}${path}`, {
      method: options.method ?? 'GET',
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      credentials: 'same-origin',
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, 'NETWORK_ERROR', 'The server could not be reached.', null)
  }
}

async function toApiError(response: Response): Promise<ApiError> {
  let problem: Record<string, unknown> = {}
  try {
    problem = (await response.json()) as Record<string, unknown>
  } catch {
    // Not JSON (a proxy error page).
  }
  const code = typeof problem.code === 'string' ? problem.code : `HTTP_${response.status}`
  const message = typeof problem.detail === 'string' ? problem.detail
    : typeof problem.title === 'string' ? problem.title : response.statusText
  const traceId = typeof problem.traceId === 'string' ? problem.traceId : response.headers.get('X-Correlation-Id')
  const retryAfter = Number(response.headers.get('Retry-After'))
  return new ApiError(response.status, code, message, traceId, (problem.errors ?? {}) as Record<string, string[]>, problem,
    Number.isFinite(retryAfter) && retryAfter > 0 ? retryAfter : null)
}

/** Calls the API; a 401 while signed in triggers one silent refresh and one retry. */
async function request(path: string, options: RequestOptions): Promise<Response> {
  let response = await send(path, options)
  if (response.status === 401 && options.auth !== false && session.get().status === 'signedIn') {
    if (await refreshSession()) response = await send(path, options)
  }
  if (!response.ok) throw await toApiError(response)
  return response
}

export async function api<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await request(path, options)
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

/** Like `api`, and also the ETag header, to send back as `ifMatch`. */
export async function apiWithEtag<T>(path: string, options: RequestOptions = {}): Promise<{ data: T; etag: string | null }> {
  const response = await request(path, options)
  return { data: (await response.json()) as T, etag: response.headers.get('ETag') }
}

/** Builds a query string from the set values only. */
export function query(params: Record<string, string | number | boolean | null | undefined | string[]>): string {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value === null || value === undefined || value === '') continue
    if (Array.isArray(value)) value.forEach((v) => search.append(key, v))
    else search.set(key, String(value))
  }
  const text = search.toString()
  return text ? `?${text}` : ''
}

/** Downloads a file response (CSV export) and returns it with the name the server gave it. */
export async function apiFile(path: string, fallbackName: string): Promise<{ blob: Blob; fileName: string }> {
  const response = await request(path, { headers: { Accept: 'text/csv' } })
  const disposition = response.headers.get('Content-Disposition') ?? ''
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)
  return { blob: await response.blob(), fileName: match ? decodeURIComponent(match[1]) : fallbackName }
}
