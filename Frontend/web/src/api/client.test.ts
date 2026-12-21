import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError, newIdempotencyKey, refreshSession, restoreSession } from './client'
import { session } from './session'

function json(status: number, body: unknown) {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

const tokens = (token: string) => ({
  accessToken: token, accessTokenExpiresAtUtc: '2026-12-15T10:00:00Z', refreshTokenExpiresAtUtc: '2027-01-14T00:00:00Z',
})

let fetchMock: ReturnType<typeof vi.fn>

beforeEach(() => {
  session.reset()
  fetchMock = vi.fn()
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('api', () => {
  it('sends the access token and the idempotency key', async () => {
    session.signIn('old-token', '2026-12-15T10:00:00Z')
    fetchMock.mockResolvedValueOnce(json(200, { ok: true }))
    const key = newIdempotencyKey()

    await api('/bookings', { method: 'POST', body: { a: 1 }, idempotencyKey: key })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe('/api/v1/bookings')
    expect(init.headers.Authorization).toBe('Bearer old-token')
    expect(init.headers['Idempotency-Key']).toBe(key)
    expect(init.body).toBe('{"a":1}')
  })

  it('refreshes once on 401 and retries with the new token', async () => {
    session.signIn('old-token', '2026-12-15T10:00:00Z')
    fetchMock
      .mockResolvedValueOnce(json(401, { code: 'UNAUTHORIZED' }))
      .mockResolvedValueOnce(json(200, tokens('new-token')))
      .mockResolvedValueOnce(json(200, { name: 'Sita' }))

    await expect(api('/me/profile')).resolves.toEqual({ name: 'Sita' })
    expect(fetchMock.mock.calls[1][0]).toBe('/api/v1/auth/refresh')
    expect(fetchMock.mock.calls[2][1].headers.Authorization).toBe('Bearer new-token')
  })

  it('signs out when the refresh is refused', async () => {
    session.signIn('old-token', '2026-12-15T10:00:00Z')
    fetchMock
      .mockResolvedValueOnce(json(401, { code: 'UNAUTHORIZED' }))
      .mockResolvedValueOnce(json(401, { code: 'REFRESH_TOKEN_INVALID' }))

    await expect(api('/me/profile')).rejects.toMatchObject({ status: 401 })
    expect(session.get().status).toBe('signedOut')
    expect(fetchMock).toHaveBeenCalledTimes(2)
  })

  it('stays signed in when the refresh hits a server error (the API restarting)', async () => {
    session.signIn('old-token', '2026-12-15T10:00:00Z')
    fetchMock
      .mockResolvedValueOnce(json(401, { code: 'UNAUTHORIZED' }))
      .mockResolvedValueOnce(new Response('Bad gateway', { status: 502 }))

    await expect(api('/me/profile')).rejects.toMatchObject({ status: 401 })
    expect(session.get().status).toBe('signedIn')
  })

  it('on page load, tries again while the API is restarting, then restores the session', async () => {
    const waits: number[] = []
    fetchMock
      .mockResolvedValueOnce(new Response('Bad gateway', { status: 502 }))
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockResolvedValueOnce(json(200, tokens('back-token')))

    await restoreSession(async (ms) => { waits.push(ms) })

    expect(session.get()).toMatchObject({ status: 'signedIn', accessToken: 'back-token' })
    expect(waits).toEqual([1000, 2000])
  })

  it('on page load, continues signed out if the API stays unreachable, and stops at once when refused', async () => {
    fetchMock.mockResolvedValue(new Response('Bad gateway', { status: 502 }))
    await restoreSession(async () => {})
    expect(session.get().status).toBe('signedOut')
    expect(fetchMock).toHaveBeenCalledTimes(5)

    session.reset()
    fetchMock.mockReset()
    fetchMock.mockResolvedValueOnce(json(401, { code: 'REFRESH_TOKEN_INVALID' }))
    await restoreSession(async () => {})
    expect(session.get().status).toBe('signedOut')
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('shares one refresh between calls made at the same moment', async () => {
    let finish: (r: Response) => void = () => {}
    fetchMock.mockReturnValueOnce(new Promise<Response>((resolve) => { finish = resolve }))

    const both = Promise.all([refreshSession(), refreshSession()])
    finish(json(200, tokens('t1')))

    await expect(both).resolves.toEqual([true, true])
    expect(fetchMock).toHaveBeenCalledTimes(1)
    expect(session.accessToken()).toBe('t1')
  })

  it('turns a problem answer into an ApiError with code and reference', async () => {
    fetchMock.mockResolvedValueOnce(json(409, {
      title: 'Conflict', detail: 'This job was already accepted.', code: 'SLOT_TAKEN', traceId: 'abc123',
      errors: { slot: ['Taken'] },
    }))

    const error = await api('/bookings', { method: 'POST', body: {} }).catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({ status: 409, code: 'SLOT_TAKEN', traceId: 'abc123', message: 'This job was already accepted.' })
    expect((error as ApiError).fieldErrors).toEqual({ slot: ['Taken'] })
  })

  it('reports a network failure as status 0', async () => {
    fetchMock.mockRejectedValueOnce(new TypeError('Failed to fetch'))
    const error = (await api('/catalog/categories').catch((e: unknown) => e)) as ApiError
    expect(error.isNetwork).toBe(true)
    expect(error.code).toBe('NETWORK_ERROR')
  })
})
