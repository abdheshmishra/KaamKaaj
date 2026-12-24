import { vi } from 'vitest'

export interface FakeCall {
  method: string
  path: string
  body: unknown
  headers: Record<string, string>
}

type Reply = { status?: number; body?: unknown; headers?: Record<string, string> }
type Handler = (call: FakeCall) => Reply | Promise<Reply>

/**
 * A stand-in for the API: routes are 'METHOD /path' (path without /api/v1 and without the query string, or with it
 * when the key includes '?'). Unknown routes answer 404 so a missing handler is obvious in a test.
 */
export function fakeApi(routes: Record<string, Reply | Handler>) {
  const calls: FakeCall[] = []
  const fetchMock = vi.fn(async (url: string, init: RequestInit = {}) => {
    const full = url.replace(/^\/api\/v1/, '')
    const method = (init.method ?? 'GET').toUpperCase()
    const call: FakeCall = {
      method, path: full,
      body: init.body instanceof FormData ? Object.fromEntries(init.body.entries()) : init.body ? JSON.parse(String(init.body)) : undefined,
      headers: (init.headers ?? {}) as Record<string, string>,
    }
    calls.push(call)
    const route = routes[`${method} ${full}`] ?? routes[`${method} ${full.split('?')[0]}`]
    const reply = typeof route === 'function' ? await route(call) : route ?? { status: 404, body: { code: 'NOT_FOUND' } }
    const status = reply.status ?? 200
    return new Response(status === 204 ? null : JSON.stringify(reply.body ?? {}), {
      status, headers: { 'Content-Type': 'application/json', ...reply.headers },
    })
  })
  vi.stubGlobal('fetch', fetchMock)
  return {
    calls,
    find: (method: string, path: string) => calls.filter((c) => c.method === method && c.path.split('?')[0] === path),
  }
}

export const tokens = {
  accessToken: 'access-1', accessTokenExpiresAtUtc: '2099-01-01T00:00:00Z', refreshTokenExpiresAtUtc: '2099-01-30T00:00:00Z',
}

export const allPermissions = ['dashboard.view', 'kyc.review', 'catalog.manage', 'pricing.manage']

/** A signed-in staff member; pass permissions to narrow what they may open. */
export function staffMe(overrides: Record<string, unknown> = {}) {
  return {
    userId: 's1', fullName: 'Asha Admin', isStaff: true, status: 'Active', roles: [{ role: 'Admin' }], activeRole: 'Admin',
    permissions: allPermissions, mustChangePassword: false,
    ...overrides,
  }
}
