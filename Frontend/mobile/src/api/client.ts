import { i18n } from '../i18n'
import { apiBase } from './config'
import { session } from './session'

/** An error answer from the API (Problem Details with `code` and `traceId`), or a network failure (status 0). */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly traceId: string | null
  readonly fieldErrors: Record<string, string[]>
  readonly details: Record<string, unknown>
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

  get isNetwork() {
    return this.status === 0
  }
}

export interface TokenBundle {
  accessToken: string
  accessTokenExpiresAtUtc: string
  refreshToken?: string | null
  refreshTokenExpiresAtUtc: string
  sessionId: string
  isNewUser?: boolean
  roleChoiceSuggested?: boolean
}

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  /** Required by actions that change money or status: create once per user action, reuse when retrying it. */
  idempotencyKey?: string
  signal?: AbortSignal
  ifMatch?: string
  /** Extra headers, e.g. If-None-Match: * when creating something that must not exist yet. */
  headers?: Record<string, string>
  /** Send the access token (default true). Sign-in calls turn it off. */
  auth?: boolean
  /** Uploads: called with 0…1 as the file goes out, for a progress bar. */
  onUploadProgress?: (fraction: number) => void
}

export function newIdempotencyKey(): string {
  // RFC 4122 v4 from Math.random: the key only has to be unique per action, not secret.
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0
    return (c === 'x' ? r : (r & 0x3) | 0x8).toString(16)
  })
}

let refreshInFlight: Promise<boolean> | null = null

/**
 * Swaps the stored refresh token for new tokens. Calls made at the same moment share one renewal, because the API
 * rotates the refresh token on every use and treats reuse of an old one as theft (ends the session).
 * Returns false when not renewed; the session ends only when the API itself refuses the token.
 */
export function refreshSession(): Promise<boolean> {
  refreshInFlight ??= (async () => {
    try {
      const refreshToken = await session.storedRefreshToken()
      if (!refreshToken) {
        await session.signOut()
        return false
      }
      const response = await fetch(`${apiBase}/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
        body: JSON.stringify({ refreshToken }),
      })
      if (response.status >= 500) return false // The API restarting says nothing about the sign-in.
      if (!response.ok) {
        await session.signOut()
        return false
      }
      const tokens = (await response.json()) as TokenBundle
      await session.signIn(tokens.accessToken, tokens.accessTokenExpiresAtUtc, tokens.refreshToken)
      return true
    } catch {
      return false // Network failure: keep the stored token; the caller sees the network error.
    } finally {
      refreshInFlight = null
    }
  })()
  return refreshInFlight
}

const restoreDelaysMs = [1000, 2000, 4000, 8000]

/**
 * App start: sign back in from the stored refresh token. While the API can't be reached, try a few times (about
 * 15 s); then carry on signed out but keep the token, so the next start (or coming back online) signs in again.
 */
export async function restoreSession(
  wait: (ms: number) => Promise<void> = (ms) => new Promise((resolve) => setTimeout(resolve, ms)),
): Promise<void> {
  if (!(await session.storedRefreshToken().catch(() => null))) {
    await session.signOut()
    return
  }
  for (const delay of [...restoreDelaysMs, null]) {
    if (await refreshSession()) return
    if (session.get().status !== 'unknown') return
    if (delay === null) break
    await wait(delay)
  }
  session.offlineSignedOut()
}

/** Back in the app after a while: renew early when the access token is about to run out (or has). */
export async function refreshIfStale(now = Date.now()): Promise<void> {
  const current = session.get()
  if (current.status === 'signedIn' && Date.parse(current.expiresAtUtc) - now > 60_000) return
  if (current.status === 'signedOut' && !(await session.storedRefreshToken().catch(() => null))) return
  await refreshSession()
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  const headers: Record<string, string> = { Accept: 'application/json', 'Accept-Language': i18n.language }
  const isForm = typeof FormData !== 'undefined' && options.body instanceof FormData
  if (options.body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  if (options.idempotencyKey) headers['Idempotency-Key'] = options.idempotencyKey
  if (options.ifMatch) headers['If-Match'] = options.ifMatch
  if (options.headers) Object.assign(headers, options.headers)
  const token = options.auth === false ? null : session.accessToken()
  if (token) headers.Authorization = `Bearer ${token}`

  if (isForm && options.onUploadProgress && typeof XMLHttpRequest !== 'undefined') {
    return sendWithProgress(`${apiBase}${path}`, options.method ?? 'POST', headers, options.body as FormData,
      options.onUploadProgress, options.signal)
  }
  try {
    return await fetch(`${apiBase}${path}`, {
      method: options.method ?? 'GET',
      headers,
      body: options.body === undefined ? undefined : isForm ? (options.body as FormData) : JSON.stringify(options.body),
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof Error && error.name === 'AbortError') throw error
    throw new ApiError(0, 'NETWORK_ERROR', 'The server could not be reached.', null)
  }
}

/**
 * fetch can't report how much of a file has gone out, so uploads that show a progress bar use XMLHttpRequest. The
 * answer is turned into a normal Response, so errors and the one silent token renewal work as for any other call.
 */
function sendWithProgress(url: string, method: string, headers: Record<string, string>, body: FormData,
  onProgress: (fraction: number) => void, signal?: AbortSignal): Promise<Response> {
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest()
    xhr.open(method, url)
    Object.entries(headers).forEach(([name, value]) => xhr.setRequestHeader(name, value))
    xhr.upload.onprogress = (event) => {
      if (event.lengthComputable && event.total > 0) onProgress(Math.min(event.loaded / event.total, 1))
    }
    xhr.onload = () => {
      onProgress(1)
      const responseHeaders = new Headers()
      xhr.getAllResponseHeaders().trim().split(/[\r\n]+/).forEach((line) => {
        const at = line.indexOf(':')
        if (at > 0) responseHeaders.append(line.slice(0, at).trim(), line.slice(at + 1).trim())
      })
      const empty = xhr.status === 204 || xhr.status === 205 || xhr.status === 304
      resolve(new Response(empty ? null : xhr.responseText, { status: xhr.status, headers: responseHeaders }))
    }
    xhr.onerror = () => reject(new ApiError(0, 'NETWORK_ERROR', 'The server could not be reached.', null))
    xhr.ontimeout = xhr.onerror
    xhr.onabort = () => reject(Object.assign(new Error('Aborted'), { name: 'AbortError' }))
    signal?.addEventListener('abort', () => xhr.abort())
    xhr.send(body)
  })
}

async function toApiError(response: Response): Promise<ApiError> {
  let problem: Record<string, unknown> = {}
  try {
    problem = (await response.json()) as Record<string, unknown>
  } catch {
    // Not JSON.
  }
  const code = typeof problem.code === 'string' ? problem.code : `HTTP_${response.status}`
  const message = typeof problem.detail === 'string' ? problem.detail
    : typeof problem.title === 'string' ? problem.title : `HTTP ${response.status}`
  const traceId = typeof problem.traceId === 'string' ? problem.traceId : response.headers.get('X-Correlation-Id')
  const retryAfter = Number(response.headers.get('Retry-After'))
  return new ApiError(response.status, code, message, traceId, (problem.errors ?? {}) as Record<string, string[]>,
    problem, Number.isFinite(retryAfter) && retryAfter > 0 ? retryAfter : null)
}

/**
 * Calls the API. A 401 while signed in triggers one silent renewal and one retry. Account calls made while the app is
 * still restoring the saved sign-in (a screen opened straight from a link) wait for it, so they carry the token.
 */
async function request(path: string, options: RequestOptions): Promise<Response> {
  if (options.auth !== false && session.get().status === 'unknown') await session.settled()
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

/** Like `api`, and also returns the ETag, to pass back as `ifMatch` when saving changes. */
export async function apiWithEtag<T>(path: string, options: RequestOptions = {}): Promise<{ data: T; etag: string | null }> {
  const response = await request(path, options)
  return { data: (await response.json()) as T, etag: response.headers.get('ETag') }
}
