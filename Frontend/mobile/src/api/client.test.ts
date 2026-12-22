import * as SecureStore from 'expo-secure-store'
import { api, refreshIfStale, refreshSession, restoreSession } from './client'
import { secureVault as mockVault } from '../test/setup'
import { refreshTokenKey, session } from './session'

jest.mock('expo-constants', () => ({ __esModule: true, default: { expoConfig: { extra: { variant: 'customer' } } } }))

const json = (status: number, body: unknown) =>
  ({ ok: status >= 200 && status < 300, status, json: async () => body, headers: { get: () => null } }) as unknown as Response

const tokens = (n: number) => ({
  accessToken: `access-${n}`, accessTokenExpiresAtUtc: new Date(Date.now() + 15 * 60_000).toISOString(),
  refreshToken: `refresh-${n}`, refreshTokenExpiresAtUtc: '2027-01-20T00:00:00Z', sessionId: 's1',
})

let fetchMock: jest.Mock
beforeEach(() => {
  mockVault.clear()
  session.reset()
  fetchMock = jest.fn()
  global.fetch = fetchMock
})

describe('sign-in session on the phone', () => {
  it('keeps the refresh token only in secure storage and the access token in memory', async () => {
    await session.signIn('access-1', tokens(1).accessTokenExpiresAtUtc, 'refresh-1')
    expect(SecureStore.setItemAsync).toHaveBeenCalledWith(refreshTokenKey, 'refresh-1', expect.anything())
    expect(mockVault.get(refreshTokenKey)).toBe('refresh-1')
    expect([...mockVault.values()]).not.toContain('access-1')
    expect(session.accessToken()).toBe('access-1')
  })

  it('sends the stored refresh token in the body and stores the new one (rotation)', async () => {
    mockVault.set(refreshTokenKey, 'refresh-1')
    fetchMock.mockResolvedValueOnce(json(200, tokens(2)))
    expect(await refreshSession()).toBe(true)
    expect(JSON.parse(fetchMock.mock.calls[0][1].body)).toEqual({ refreshToken: 'refresh-1' })
    expect(mockVault.get(refreshTokenKey)).toBe('refresh-2')
    expect(session.accessToken()).toBe('access-2')
  })

  it('an account call made while the saved sign-in is still being restored waits for it and sends the token', async () => {
    mockVault.set(refreshTokenKey, 'refresh-1')
    fetchMock.mockImplementation(async (url: string) => (url.endsWith('/auth/refresh') ? json(200, tokens(2)) : json(200, { ok: true })))
    const early = api('/provider-applications/me') // A screen opened straight from a link, before the restore.
    await restoreSession()
    await early
    const call = fetchMock.mock.calls.find(([url]) => String(url).endsWith('/provider-applications/me'))
    expect(call?.[1].headers.Authorization).toBe('Bearer access-2')
    expect(fetchMock.mock.calls.map(([url]) => String(url).replace(/^.*\/api\/v1/, ''))).toEqual(['/auth/refresh', '/provider-applications/me'])
  })

  it('calls made together share one renewal (an old token is never sent twice)', async () => {
    mockVault.set(refreshTokenKey, 'refresh-1')
    fetchMock.mockResolvedValueOnce(json(200, tokens(2)))
    const results = await Promise.all([refreshSession(), refreshSession(), refreshSession()])
    expect(results).toEqual([true, true, true])
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('a refused token ends the session and deletes it from the phone', async () => {
    mockVault.set(refreshTokenKey, 'refresh-old')
    fetchMock.mockResolvedValueOnce(json(401, { code: 'SESSION_REVOKED' }))
    expect(await refreshSession()).toBe(false)
    expect(session.get().status).toBe('signedOut')
    expect(mockVault.has(refreshTokenKey)).toBe(false)
  })

  it('a server error or no connection keeps the stored token', async () => {
    mockVault.set(refreshTokenKey, 'refresh-1')
    fetchMock.mockResolvedValueOnce(json(503, {})).mockRejectedValueOnce(new TypeError('Network request failed'))
    expect(await refreshSession()).toBe(false)
    expect(await refreshSession()).toBe(false)
    expect(mockVault.get(refreshTokenKey)).toBe('refresh-1')
  })

  it('on start with no stored token: signed out, no call', async () => {
    await restoreSession(async () => undefined)
    expect(session.get().status).toBe('signedOut')
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('on start while the API is unreachable: tries again, then carries on signed out but keeps the token', async () => {
    mockVault.set(refreshTokenKey, 'refresh-1')
    fetchMock.mockRejectedValue(new TypeError('Network request failed'))
    const waits: number[] = []
    await restoreSession(async (ms) => { waits.push(ms) })
    expect(waits).toEqual([1000, 2000, 4000, 8000])
    expect(session.get().status).toBe('signedOut')
    expect(mockVault.get(refreshTokenKey)).toBe('refresh-1')
  })

  it('back in the app: renews only when the access token is nearly used up', async () => {
    mockVault.set(refreshTokenKey, 'refresh-1')
    await session.signIn('access-1', new Date(Date.now() + 10 * 60_000).toISOString(), null)
    await refreshIfStale()
    expect(fetchMock).not.toHaveBeenCalled()
    fetchMock.mockResolvedValueOnce(json(200, tokens(2)))
    await refreshIfStale(Date.now() + 9.5 * 60_000)
    expect(fetchMock).toHaveBeenCalledTimes(1)
    expect(session.accessToken()).toBe('access-2')
  })

  it('a 401 renews once and repeats the call with the new token', async () => {
    mockVault.set(refreshTokenKey, 'refresh-1')
    await session.signIn('access-1', tokens(1).accessTokenExpiresAtUtc, null)
    fetchMock
      .mockResolvedValueOnce(json(401, { code: 'UNAUTHORIZED' }))
      .mockResolvedValueOnce(json(200, tokens(2)))
      .mockResolvedValueOnce(json(200, { ok: 1 }))
    expect(await api('/auth/me')).toEqual({ ok: 1 })
    expect(fetchMock.mock.calls[2][1].headers.Authorization).toBe('Bearer access-2')
  })
})
