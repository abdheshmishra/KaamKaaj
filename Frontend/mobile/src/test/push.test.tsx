import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react-native'
import * as Notifications from 'expo-notifications'
import { router } from 'expo-router'
import type { ReactNode } from 'react'
import { Linking } from 'react-native'
import { session } from '../api/session'
import { PushPrompt, PushSetting } from '../components/PushPrompt'
import { hrefFromLink } from '../lib/links'
import { syncPush, usePush } from '../lib/push'

// Step 7.6: notifications (asked after an explanation, registered with the API, turned off when the phone's permission
// is taken away) and opening the right screen from a notification or a link.
jest.mock('../api/config', () => ({ ...jest.requireActual('../api/config'), easProjectId: 'project-1' }))
const mockMemory = new Map<string, string>()
jest.mock('../lib/storage', () => ({
  storage: {
    get: async (key: string) => mockMemory.get(key) ?? null,
    set: async (key: string, value: string) => { mockMemory.set(key, value) },
    remove: async (key: string) => { mockMemory.delete(key) },
  },
}))
let mockTapListener: ((response: unknown) => void) | undefined
jest.mock('expo-notifications', () => ({
  getPermissionsAsync: jest.fn(),
  requestPermissionsAsync: jest.fn(),
  getExpoPushTokenAsync: jest.fn(),
  setNotificationChannelAsync: jest.fn(),
  setNotificationHandler: jest.fn(),
  getLastNotificationResponse: jest.fn(() => null),
  addNotificationResponseReceivedListener: jest.fn((listener: (r: unknown) => void) => {
    mockTapListener = listener
    return { remove: jest.fn() }
  }),
  AndroidImportance: { HIGH: 4 },
}))
jest.mock('expo-router', () => ({ router: { push: jest.fn() } }))
const notifications = Notifications as jest.Mocked<typeof Notifications>
const permission = (granted: boolean, canAskAgain = true) =>
  ({ granted, canAskAgain, status: granted ? 'granted' : 'undetermined' }) as unknown as Notifications.NotificationPermissionsStatus

type Call = { method: string; path: string; body: unknown; headers: Record<string, string> }
let calls: Call[] = []
function fakeApi() {
  Object.defineProperty(globalThis, 'fetch', {
    configurable: true, writable: true,
    value: jest.fn(async (url: string, init?: RequestInit) => {
      calls.push({ method: init?.method ?? 'GET', path: url.replace(/^.*\/api\/v1/, ''),
        body: typeof init?.body === 'string' ? JSON.parse(init.body) : undefined, headers: (init?.headers ?? {}) as Record<string, string> })
      const status = init?.method === 'POST' ? 204 : 200
      return { ok: true, status, json: async () => ({ registered: true }), headers: { get: () => null } } as unknown as Response
    }),
  })
}

let queryClient: QueryClient
const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>

beforeEach(async () => {
  jest.clearAllMocks()
  mockMemory.clear()
  calls = []
  fakeApi()
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  await session.signIn('access-1', new Date(Date.now() + 3_600_000).toISOString(), 'refresh-1')
  notifications.getExpoPushTokenAsync.mockResolvedValue({ type: 'expo', data: 'ExponentPushToken[abc]' })
})
afterEach(() => { queryClient.clear(); session.reset() })

it('explains first, then asks the phone and registers this phone with the API', async () => {
  notifications.getPermissionsAsync.mockResolvedValue(permission(false))
  notifications.requestPermissionsAsync.mockResolvedValue(permission(true))
  await render(<PushPrompt reason="We'll tell you when the worker accepts." />, { wrapper })

  expect(await screen.findByText("We'll tell you when the worker accepts.")).toBeTruthy()
  expect(notifications.requestPermissionsAsync).not.toHaveBeenCalled()
  notifications.getPermissionsAsync.mockResolvedValue(permission(true))
  await fireEvent.press(screen.getByTestId('push-turn-on'))

  await waitFor(() => expect(calls.filter((c) => c.path === '/me/device-tokens')).toHaveLength(1))
  const put = calls.find((c) => c.path === '/me/device-tokens')!
  expect(put.method).toBe('PUT')
  expect(put.body).toEqual({ token: 'ExponentPushToken[abc]', platform: 'ios', app: 'CustomerApp' })
  expect(put.headers.Authorization).toBe('Bearer access-1')
  expect(notifications.getExpoPushTokenAsync).toHaveBeenCalledWith({ projectId: 'project-1' })
  await waitFor(() => expect(screen.queryByTestId('push-prompt')).toBeNull())
})

it('"Not now" hides the explanation without asking the phone, and it stays hidden', async () => {
  notifications.getPermissionsAsync.mockResolvedValue(permission(false))
  await render(<PushPrompt reason="Why" />, { wrapper })
  await fireEvent.press(await screen.findByTestId('push-not-now'))

  await waitFor(() => expect(screen.queryByTestId('push-prompt')).toBeNull())
  expect(notifications.requestPermissionsAsync).not.toHaveBeenCalled()
  await render(<PushPrompt reason="Why" />, { wrapper })
  await act(async () => { await queryClient.refetchQueries() })
  expect(screen.queryByTestId('push-prompt')).toBeNull()
  expect(calls).toHaveLength(0)
})

it('Account shows whether notifications are on, and the phone settings when they were refused', async () => {
  notifications.getPermissionsAsync.mockResolvedValue(permission(false, false))
  const openSettings = jest.spyOn(Linking, 'openSettings').mockResolvedValue(undefined)
  await render(<PushSetting />, { wrapper })
  expect(await screen.findByText("Notifications are turned off for this app in your phone's settings.")).toBeTruthy()
  await fireEvent.press(screen.getByTestId('push-settings'))
  expect(openSettings).toHaveBeenCalled()

  notifications.getPermissionsAsync.mockResolvedValue(permission(true))
  await act(async () => { await queryClient.refetchQueries() })
  expect(await screen.findByText('Notifications are on for this phone.')).toBeTruthy()
})

it('registers again after sign-in, and turns push off on the server when the phone permission was taken away', async () => {
  notifications.getPermissionsAsync.mockResolvedValue(permission(true))
  await syncPush()
  expect(calls.map((c) => `${c.method} ${c.path}`)).toEqual(['PUT /me/device-tokens'])

  notifications.getPermissionsAsync.mockResolvedValue(permission(false, false))
  await syncPush()
  const disable = calls[1]
  expect(`${disable.method} ${disable.path}`).toBe('POST /me/device-tokens/disable')
  expect(disable.body).toEqual({ token: 'ExponentPushToken[abc]' })
  expect(disable.headers['Idempotency-Key']).toBeTruthy()
  await syncPush()
  expect(calls).toHaveLength(2) // nothing more to turn off
})

it('tapping a notification opens the screen in its link; unknown links are ignored', async () => {
  notifications.getPermissionsAsync.mockResolvedValue(permission(false))
  function Root() { usePush(); return null }
  await render(<Root />, { wrapper })
  const tap = (url: string) => act(() => mockTapListener!({ notification: { request: { content: { data: { url } } } } }))

  await tap('workermarketplace-provider://work/job/0193a5c1-5a10')
  await tap('workermarketplace://settings/delete-account')

  expect(router.push).toHaveBeenCalledTimes(1)
  expect(router.push).toHaveBeenCalledWith('/work/job/0193a5c1-5a10')
})

it('links: both app schemes and plain paths open the screens a message can be about', () => {
  expect(hrefFromLink('workermarketplace://booking/abc-1')).toBe('/booking/abc-1')
  expect(hrefFromLink('workermarketplace://booking/abc-1/review')).toBe('/booking/abc-1/review')
  expect(hrefFromLink('workermarketplace-provider://work/request/r1?x=1')).toBe('/work/request/r1')
  expect(hrefFromLink('/quotes/q1/compare')).toBe('/quotes/q1/compare')
  expect(hrefFromLink('workermarketplace-provider://not-provider')).toBe('/not-provider')
  expect(hrefFromLink('https://evil.example/booking/1')).toBeNull()
  expect(hrefFromLink('workermarketplace://booking/../account')).toBeNull()
  expect(hrefFromLink('workermarketplace://account/profile')).toBeNull()
})
