import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import type { ReactNode } from 'react'
import { Linking, Text } from 'react-native'
import { helpUrl } from '../lib/help'
import { refreshTokenKey, session } from '../api/session'
import { secureVault } from './setup'
import Code from '../app/code'
import SignIn from '../app/sign-in'

// A-01 → A-02 → home, with the real screens and a fake API.
const response = (status: number, body: unknown) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: () => null } }) as unknown as Response

function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}
let queryClient: QueryClient

const routes = {
  'sign-in': SignIn,
  code: Code,
  '(customer)/index': () => <Text>Customer home</Text>,
  'complete-profile': () => <Text>Finish profile</Text>,
}

const me = (profileComplete: boolean) => ({
  userId: 'u1', phone: '+9779800000151', fullName: 'Test Customer', preferredLanguage: 'en', status: 'Active',
  profileComplete, terms: { requiredVersions: {}, acceptanceRequired: false, ageConfirmed18: true }, restriction: null,
  roles: [{ role: 'Customer' }], activeRole: 'Customer',
})

let fetchMock: jest.Mock
beforeEach(() => {
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  secureVault.clear()
  session.reset()
  fetchMock = jest.fn(async (url: string) => {
    if (url.endsWith('/auth/send-otp')) {
      return response(200, { expiresAtUtc: new Date(Date.now() + 300_000).toISOString(),
        resendAvailableAtUtc: new Date(Date.now() + 60_000).toISOString() })
    }
    if (url.endsWith('/auth/verify-otp')) {
      return response(200, { accessToken: 'access-1', accessTokenExpiresAtUtc: new Date(Date.now() + 900_000).toISOString(),
        refreshToken: 'refresh-1', refreshTokenExpiresAtUtc: '2027-01-20T00:00:00Z', sessionId: 's1' })
    }
    if (url.endsWith('/auth/me')) return response(200, me(true))
    return response(404, {})
  })
  Object.defineProperty(globalThis, 'fetch', { value: fetchMock, writable: true, configurable: true })
})

it('refuses a number that is not a Nepal mobile number, without calling the API', async () => {
  await renderRouter(routes, { initialUrl: '/sign-in', wrapper })
  await fireEvent.changeText(await screen.findByTestId('phone'), '12345')
  await fireEvent.press(screen.getByTestId('send-code'))
  expect(await screen.findByText('Enter a 10-digit Nepal mobile number starting with 97 or 98.')).toBeTruthy()
  expect(fetchMock).not.toHaveBeenCalled()
})

it('signs in as the customer app with the code and keeps the sign-in in secure storage', async () => {
  const r = await renderRouter(routes, { initialUrl: '/sign-in', wrapper })
  await fireEvent.changeText(await screen.findByTestId('phone'), '98000 00151')
  await fireEvent.press(screen.getByTestId('send-code'))
  expect(await screen.findByText('Sent to +977 9800-000-151.')).toBeTruthy()

  await fireEvent.changeText(screen.getByTestId('code'), '123456') // sends itself on the 6th digit
  expect(await screen.findByText('Customer home')).toBeTruthy()
  expect(r.getPathname()).toBe('/')

  const verify = fetchMock.mock.calls.find(([url]) => url.endsWith('/auth/verify-otp'))!
  expect(JSON.parse(verify[1].body)).toMatchObject({ phone: '9800000151', code: '123456', app: 'CustomerApp' })
  expect(secureVault.get(refreshTokenKey)).toBe('refresh-1')
  expect(session.accessToken()).toBe('access-1')
})

it('sends a new account to finish the profile first', async () => {
  const base = fetchMock.getMockImplementation()!
  fetchMock.mockImplementation(async (url: string) => (url.endsWith('/auth/me') ? response(200, me(false)) : base(url)))
  await renderRouter(routes, { initialUrl: '/sign-in', wrapper })
  await fireEvent.changeText(await screen.findByTestId('phone'), '9800000151')
  await fireEvent.press(screen.getByTestId('send-code'))
  await screen.findByTestId('code')
  await fireEvent.changeText(screen.getByTestId('code'), '123456')
  await waitFor(() => expect(screen.getByText('Finish profile')).toBeTruthy())
})

it('opens the terms and privacy policy on the website (D-130)', async () => {
  const open = jest.spyOn(Linking, 'openURL').mockResolvedValue(undefined)
  await renderRouter(routes, { initialUrl: '/sign-in', wrapper })
  await fireEvent.press(screen.getByTestId('terms-link'))
  await fireEvent.press(screen.getByTestId('privacy-link'))
  expect(open).toHaveBeenNthCalledWith(1, helpUrl('terms'))
  expect(open).toHaveBeenNthCalledWith(2, helpUrl('privacy'))
  expect(helpUrl('provider-agreement')).toMatch(/\/help\/provider-agreement$/)
  open.mockRestore()
})
