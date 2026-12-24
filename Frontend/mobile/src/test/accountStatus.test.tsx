import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen } from 'expo-router/testing-library'
import type { ReactNode } from 'react'
import { Text } from 'react-native'
import { session } from '../api/session'
import AccountStatus from '../app/account-status'
import Start from '../app/index'
import { RestrictedNotice } from '../account/RestrictedNotice'

// Step 10.9: what changes for a person an admin restricts or suspends (A-06), as on the website — real screens, fake API.
const response = (status: number, body: unknown) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: () => null } }) as unknown as Response

function fakeMe(status: string, reason: string | null) {
  const me = {
    userId: 'u1', phone: '+9779800000151', fullName: 'Sita Customer', preferredLanguage: 'en', status, profileComplete: true,
    terms: { requiredVersions: {}, acceptanceRequired: false, ageConfirmed18: true },
    restriction: status === 'Active' ? null : { reason, since: '2026-12-24T09:00:00Z' }, roles: [{ role: 'Customer' }], activeRole: 'Customer',
  }
  Object.defineProperty(globalThis, 'fetch', {
    value: jest.fn(async (url: string) => (String(url).endsWith('/auth/me') ? response(200, me) : response(404, {}))),
    writable: true, configurable: true,
  })
}

let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}
beforeEach(async () => {
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' } } })
  session.reset()
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
})
afterEach(() => queryClient.clear())

const Home = () => <><Text>Home screen</Text><RestrictedNotice /></>
const routes = { index: Start, '(customer)/index': Home, '(customer)/bookings': () => <Text>Bookings screen</Text>, 'account-status': AccountStatus }

it('a restricted customer sees the banner at home and the reason and what they can still do behind it', async () => {
  fakeMe('Restricted', 'Several bookings were cancelled at the last minute.')
  await renderRouter(routes, { initialUrl: '/', wrapper })
  expect(await screen.findByText("Your account is restricted. You can't make new bookings or quote requests.")).toBeTruthy()

  await fireEvent.press(screen.getByTestId('restricted-notice'))
  expect(await screen.findByText('Your account is restricted')).toBeTruthy()
  expect(screen.getByText('Several bookings were cancelled at the last minute.')).toBeTruthy()
  expect(screen.getByText('• Report problems')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('status-bookings'))
  expect(await screen.findByText('Bookings screen')).toBeTruthy()
})

it('a suspended account opens on the notice instead of the home screen', async () => {
  fakeMe('Suspended', null)
  await renderRouter(routes, { initialUrl: '/', wrapper })
  expect(await screen.findByText('Your account is suspended')).toBeTruthy()
  expect(screen.getByText('Contact support for details.')).toBeTruthy()
  expect(screen.getByText('• Pay outstanding amounts')).toBeTruthy()
  expect(screen.queryByText('Home screen')).toBeNull()
})

it('an active account shows no banner', async () => {
  fakeMe('Active', null)
  await renderRouter(routes, { initialUrl: '/', wrapper })
  expect(await screen.findByText('Home screen')).toBeTruthy()
  expect(screen.queryByTestId('restricted-notice')).toBeNull()
})
