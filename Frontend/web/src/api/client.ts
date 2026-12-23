import { i18n } from '../i18n'
import { session } from './session'
import type { TokenBundle } from './types'

export const apiBase = '/api/v1'

/** An error answer from the API (RFC 7807 Problem Details with `code` and `traceId`), or a network failure. */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly traceId: string | null
  readonly fieldErrors: Record<string, string[]>
  /** Extra values the API adds for this error, e.g. `attemptsRemaining`. */
  readonly details: Record<string, unknown>
  /** Seconds to wait, from the Retry-After header of a 429 answer. */
  readonly retryAfterSeconds: number | null

  constructor(status: number, code: string, message: string, traceId: string | null,
    fieldErrors: Record<string, string[]> = {}, details: Record<string, unknown> = {},
    retryAfterSeconds: number | null = null) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.traceId = traceId
    this.fieldErrors = fieldErrors
    this.details = details
    this.retryAfterSeconds = retryAfterSeconds
  }

  /** No answer at all (offline, server down). Status 0. */
  get isNetwork() {
    return this.status === 0
  }
}

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  /**
   * Required by actions that change money or status (NFR-REL-001). Create it once per user action with
   * `newIdempotencyKey()` and reuse it when retrying that same action, so the API does it only once.
   */
  idempotencyKey?: string
  signal?: AbortSignal
  /** The ETag from the last read, for updates the API protects against lost changes (412 if it changed). */
  ifMatch?: string
  /** Send the access token (default true). Sign-in calls turn it off. */
  auth?: boolean
  /** Other request headers, e.g. `If-None-Match: *` when creating something that must not exist yet. */
  headers?: Record<string, string>
}

export function newIdempotencyKey(): string {
  return crypto.randomUUID()
}

let refreshInFlight: Promise<boolean> | null = null

/**
 * Swaps the refresh cookie for a new access token. Calls made at the same moment share one refresh, because the
 * API rotates the refresh token on every use and treats reuse of an old one as theft (revokes the session).
 */
export function refreshSession(): Promise<boolean> {
  refreshInFlight ??= (async () => {
    try {
      const response = await fetch(`${apiBase}/auth/refresh`, { method: 'POST', credentials: 'same-origin' })
      // A server or proxy error (the API restarting or being updated) says nothing about the sign-in: keep it,
      // like a network failure. Only the server's own refusal ends the session.
      if (response.status >= 500) return false
      if (!response.ok) {
        session.signOut()
        return false
      }
      const tokens = (await response.json()) as TokenBundle
      if (!tokens.accessToken) {
        session.signOut()
        return false
      }
      session.signIn(tokens.accessToken, tokens.accessTokenExpiresAtUtc)
      return true
    } catch {
      // Network failure: keep the current state; the caller sees the network error.
      return false
    } finally {
      refreshInFlight = null
    }
  })()
  return refreshInFlight
}

const restoreDelaysMs = [1000, 2000, 4000, 8000]

/**
 * Page load: the access token lives in memory, so the session comes back from the refresh cookie. While the API is
 * unreachable or restarting the answer says nothing about the sign-in, so try again a few times (about 15 s in all)
 * instead of leaving the page waiting. If it is still unreachable, continue signed out for now; the cookie is kept,
 * so a later reload signs the person back in.
 */
export async function restoreSession(
  wait: (ms: number) => Promise<void> = (ms) => new Promise((resolve) => setTimeout(resolve, ms)),
): Promise<void> {
  for (const delay of [...restoreDelaysMs, null]) {
    if (await refreshSession()) return
    if (session.get().status !== 'unknown') return // refused (signed out), or signed in meanwhile
    if (delay === null) break
    await wait(delay)
  }
  session.signOut()
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  const isForm = options.body instanceof FormData // The browser sets the multipart boundary itself.
  if (options.body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  if (options.idempotencyKey) headers['Idempotency-Key'] = options.idempotencyKey
  if (options.ifMatch) headers['If-Match'] = options.ifMatch
  if (options.headers) Object.assign(headers, options.headers)
  headers['Accept-Language'] = i18n.language
  const token = options.auth === false ? null : session.accessToken()
  if (token) headers.Authorization = `Bearer ${token}`

  try {
    return await fetch(`${apiBase}${path}`, {
      method: options.method ?? 'GET',
      headers,
      body: options.body === undefined ? undefined : isForm ? (options.body as FormData) : JSON.stringify(options.body),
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
    // Not JSON (e.g. a proxy error page).
  }
  const code = typeof problem.code === 'string' ? problem.code : `HTTP_${response.status}`
  const message = typeof problem.detail === 'string' ? problem.detail
    : typeof problem.title === 'string' ? problem.title : response.statusText
  const traceId = typeof problem.traceId === 'string' ? problem.traceId : response.headers.get('X-Correlation-Id')
  const fieldErrors = (problem.errors ?? {}) as Record<string, string[]>
  const retryAfter = Number(response.headers.get('Retry-After'))
  return new ApiError(response.status, code, message, traceId, fieldErrors, problem,
    Number.isFinite(retryAfter) && retryAfter > 0 ? retryAfter : null)
}

/**
 * Calls the API. A 401 while signed in triggers one silent refresh and one retry (DESIGN_SYSTEM §5.2
 * "Session expired"); if the refresh fails the session ends and the 401 is thrown.
 */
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

/** Like `api`, and also returns the ETag the API sent, to pass back as `ifMatch` when saving changes. */
export async function apiWithEtag<T>(path: string, options: RequestOptions = {}): Promise<{ data: T; etag: string | null }> {
  const response = await request(path, options)
  return { data: (await response.json()) as T, etag: response.headers.get('ETag') }
}
