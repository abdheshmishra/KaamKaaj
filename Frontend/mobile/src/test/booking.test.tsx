import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import type { ReactNode } from 'react'
import { Text } from 'react-native'
import { session } from '../api/session'
import BookWhereWhen from '../app/book/[serviceId]'
import Confirm from '../app/book/confirm'
import Providers from '../app/book/providers'
import Sent from '../app/book/sent'
import Service from '../app/service/[serviceId]'
import { bookingDraft, signInReturn } from '../booking/draft'
import { addDays, nepalToday } from '../lib/format'

// C-04 → C-05 → C-06 → C-08 → sent, with the real screens and a fake API.
const response = (status: number, body: unknown) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: () => null } }) as unknown as Response

let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}

const routes = {
  'service/[serviceId]': Service,
  'book/[serviceId]': BookWhereWhen,
  'book/providers': Providers,
  'book/confirm': Confirm,
  'book/sent': Sent,
  'sign-in': () => <Text>Sign-in screen</Text>,
  '(customer)/bookings': () => <Text>Bookings tab</Text>,
}

const tomorrow = addDays(nepalToday(), 1)
const slotStart = `${tomorrow}T04:15:00Z` // 10:00 in Kathmandu
const slotEnd = `${tomorrow}T04:45:00Z`
const service = {
  serviceId: 'svc-1', name: 'Tap repair', description: 'Fix a dripping tap.', bookingMode: 'FixedPrice', priceBasis: 'Fixed',
  minPrice: 400, maxPrice: 900, unitName: null, minHours: null, category: { categoryId: 'cat-1', name: 'Plumbing' },
  whatsIncluded: null, defaultDurationMinutes: 30, maxQuantity: 1, visitFee: null, inspectionFee: null, feeDisclosure: null, isActive: true,
}
const address = {
  addressId: 'addr-1', label: 'Home', streetLandmark: 'Opposite the school', hasPin: false, isDefault: true, etag: '1',
  ward: { wardId: 31, wardNo: 3, municipality: { municipalityId: 3, name: 'Sample Metro' }, district: { districtId: 1, name: 'Sample District' }, isEnabled: true },
}
const provider = {
  providerId: 'prov-1', type: 'Individual', displayName: 'Hari T.', photo: null, badges: ['PhoneVerified', 'IdVerified'],
  ratingAverage: 4.8, ratingCount: 16, completedJobCount: 16, memberSince: '2026-12-01', isNew: false, priceBasis: 'Fixed',
  rate: 650, unitName: null, estimatedTotal: 650, freeAtSlot: true, nextAvailableAtUtc: slotStart,
}
const preview = {
  priceBasis: 'Fixed', unitPrice: 650, quantity: null, unitName: null, lines: [{ label: 'Fixed price', amount: 650 }],
  estimatedTotal: 650, visitFee: null, visitFeeDisclosure: null, isStartingPrice: false, paymentTiming: 'AfterWork',
  cancellation: { freeUntil: 'TravelStart', feeAfter: 0 }, responseWindowMinutes: 120, providerResponseDueAtUtc: slotStart,
}

let fetchMock: jest.Mock
beforeEach(async () => {
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  bookingDraft.clear()
  signInReturn.take()
  session.reset()
  fetchMock = jest.fn(async (url: string, init?: RequestInit) => {
    const path = url.replace(/^.*\/api\/v1/, '').split('?')[0]
    if (path === '/catalog/services/svc-1') return response(200, service)
    if (path === '/catalog/services/svc-1/slots') {
      return response(200, { date: tomorrow, responseWindows: { sameDayMinutes: 60, scheduledMinutes: 240 }, slotMinutes: 30,
        slots: [{ slotStartUtc: slotStart, slotEndUtc: slotEnd, localStart: '10:00', hasAvailableProvider: true }] })
    }
    if (path === '/me/addresses') return response(200, { items: [address] })
    if (path === '/providers/search') return response(200, { totalCount: 1, nextCursor: null, items: [provider] })
    if (path === '/providers/prov-1') return response(200, { ...provider, bio: null, isBookable: true, badges: [], services: [], areas: [] })
    if (path === '/bookings/price-preview') return response(200, preview)
    if (path === '/bookings' && init?.method === 'POST') {
      return response(201, { publicId: 'bk-1', bookingNumber: 'WM-10001', status: 'Requested', allowedActions: [] })
    }
    return response(404, { title: 'Not found' })
  })
  Object.defineProperty(globalThis, 'fetch', { value: fetchMock, writable: true, configurable: true })
})

async function signIn() {
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
}

async function chooseTomorrowAt10(describe = 'Kitchen tap drips.') {
  await fireEvent.press(await screen.findByTestId(`day-${tomorrow}`))
  await fireEvent.press(await screen.findByTestId(`slot-${slotStart}`))
  if (describe) await fireEvent.changeText(screen.getByTestId('description'), describe)
  await fireEvent.press(screen.getByTestId('see-providers'))
}

it('books a fixed-price job from the service page to "request sent", sending the price the customer saw', async () => {
  await signIn()
  const r = await renderRouter(routes, { initialUrl: '/service/svc-1', wrapper })
  await fireEvent.press(await screen.findByTestId('book-now'))
  expect(await screen.findByText('Home — Opposite the school')).toBeTruthy() // main address chosen for them
  await chooseTomorrowAt10()

  expect(await screen.findByText('Hari T.')).toBeTruthy()
  expect(screen.getByText('Rs. 650 fixed')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('select-provider'))

  expect(await screen.findByTestId('estimated-total')).toHaveTextContent('Rs. 650')
  await fireEvent.press(screen.getByTestId('payment-Cash'))
  await fireEvent.press(screen.getByTestId('send-booking'))
  await fireEvent.press(await screen.findByTestId('confirm-yes')) // "are you sure" first

  expect(await screen.findByTestId('sent-title')).toHaveTextContent('Request sent to Hari T.')
  expect(r.getPathname()).toBe('/book/sent')
  const [, init] = fetchMock.mock.calls.find(([url, i]) => url.endsWith('/bookings') && i?.method === 'POST')!
  expect(JSON.parse(init.body)).toMatchObject({
    serviceId: 'svc-1', providerId: 'prov-1', addressId: 'addr-1', slotStartUtc: slotStart, slotEndUtc: slotEnd,
    description: 'Kitchen tap drips.', uploadIds: [], paymentMethod: 'Cash', expectedEstimatedTotal: 650,
  })
  expect(init.headers['Idempotency-Key']).toBeTruthy()
  expect(bookingDraft.get()).toBeNull()
})

it('asks for the time and the problem before searching', async () => {
  await signIn()
  await renderRouter(routes, { initialUrl: '/book/svc-1', wrapper })
  await screen.findByText('Home — Opposite the school')
  await fireEvent.press(screen.getByTestId('see-providers'))
  expect(await screen.findByText('Choose a time.')).toBeTruthy()
  await fireEvent.press(await screen.findByTestId(`day-${tomorrow}`))
  await fireEvent.press(await screen.findByTestId(`slot-${slotStart}`))
  await fireEvent.press(screen.getByTestId('see-providers'))
  expect(await screen.findByText('Describe the problem.')).toBeTruthy()
  expect(fetchMock.mock.calls.some(([url]) => url.includes('/providers/search'))).toBe(false)
})

it('a visitor picks an area, and choosing a provider asks them to sign in first, coming back to review and send', async () => {
  bookingDraft.set({ serviceId: 'svc-1', wardId: 31, date: tomorrow, slotStartUtc: slotStart, slotEndUtc: slotEnd, description: 'Drips.' })
  session.reset()
  await session.signOut()
  await renderRouter(routes, { initialUrl: '/book/providers', wrapper })
  await fireEvent.press(await screen.findByTestId('select-provider'))
  expect(await screen.findByText('Sign-in screen')).toBeTruthy()
  expect(bookingDraft.get()?.providerId).toBe('prov-1')
  expect(signInReturn.take()).toBe('/book/confirm')
})

it('the price changed while reviewing: shows the new price, and sending again agrees to it with a new key', async () => {
  await signIn()
  bookingDraft.set({ serviceId: 'svc-1', wardId: 31, addressId: 'addr-1', date: tomorrow, slotStartUtc: slotStart, slotEndUtc: slotEnd,
    description: 'Drips.', providerId: 'prov-1' })
  const base = fetchMock.getMockImplementation()!
  fetchMock.mockImplementation(async (url: string, init?: RequestInit) => (url.endsWith('/bookings') && init?.method === 'POST'
    ? response(409, { title: 'Price changed', code: 'PRICE_CHANGED', preview: { ...preview, estimatedTotal: 700, lines: [{ label: 'Fixed price', amount: 700 }] } })
    : base(url, init)))
  await renderRouter(routes, { initialUrl: '/book/confirm', wrapper })
  await screen.findByTestId('estimated-total')
  await fireEvent.press(screen.getByTestId('payment-Cash'))
  await fireEvent.press(screen.getByTestId('send-booking'))
  await fireEvent.press(await screen.findByTestId('confirm-yes'))
  expect(await screen.findByText(/price changed/i)).toBeTruthy()
  await waitFor(() => expect(screen.getByTestId('estimated-total')).toHaveTextContent('Rs. 700'))

  // Sending again (now agreeing to the new price) uses a new key, so the server doesn't replay the refused request.
  await fireEvent.press(screen.getByTestId('send-booking'))
  await fireEvent.press(await screen.findByTestId('confirm-yes'))
  await waitFor(() => expect(fetchMock.mock.calls.filter(([url, i]) => url.endsWith('/bookings') && i?.method === 'POST')).toHaveLength(2))
  const sends = fetchMock.mock.calls.filter(([url, i]) => url.endsWith('/bookings') && i?.method === 'POST')
  expect(sends[0][1].headers['Idempotency-Key']).not.toBe(sends[1][1].headers['Idempotency-Key'])
  expect(JSON.parse(sends[1][1].body).expectedEstimatedTotal).toBe(700)
})
