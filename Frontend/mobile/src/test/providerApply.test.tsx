import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import type { ReactNode } from 'react'
import { session } from '../api/session'
import ProviderHome from '../app/(provider)/index'
import Profile from '../app/(provider)/profile'
import ApplicationStep from '../app/apply/[step]'
import ApplicationReview from '../app/apply/review'
import NotProvider from '../app/not-provider'
import DaysOff from '../app/work/settings/days-off'
import HoursSettings from '../app/work/settings/hours'
import ServicesSettings from '../app/work/settings/services'

// Step 7.5: becoming a provider in the provider app (start, the steps, review and send) and the provider settings
// after approval (profile, services and rates, hours, days off) — with the real screens and a fake API.
jest.mock('../api/config', () => ({ ...jest.requireActual('../api/config'), variant: 'provider', clientApp: 'ProviderApp' }))

type Reply = { status?: number; body?: unknown; etag?: string }
type Call = { method: string; path: string; body: unknown; headers: Record<string, string> }
const response = (status: number, body: unknown, etag?: string) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: (h: string) => (h === 'ETag' ? etag ?? null : null) } }) as unknown as Response

let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}
let calls: Call[] = []
/** Answers "METHOD /path" (exact query first, then without it), 404 otherwise; a list answers each call in turn. */
function fakeApi(table: Record<string, Reply | Reply[]>) {
  const used: Record<string, number> = {}
  const fetchMock = jest.fn(async (url: string, init?: RequestInit) => {
    const method = init?.method ?? 'GET'
    const [path, query] = url.replace(/^.*\/api\/v1/, '').split('?')
    const body = init?.body && typeof init.body === 'string' ? JSON.parse(init.body) : undefined
    calls.push({ method, path, body, headers: (init?.headers ?? {}) as Record<string, string> })
    const key = table[`${method} ${path}?${query}`] ? `${method} ${path}?${query}` : `${method} ${path}`
    const entry = table[key]
    const reply = Array.isArray(entry) ? entry[Math.min((used[key] = (used[key] ?? -1) + 1), entry.length - 1)] : entry
    return reply ? response(reply.status ?? 200, reply.body ?? {}, reply.etag) : response(404, { title: 'Not found' })
  })
  Object.defineProperty(globalThis, 'fetch', { value: fetchMock, writable: true, configurable: true })
}
const sent = (method: string, path: string) => calls.filter((c) => c.method === method && c.path === path)

const routes = {
  'not-provider': NotProvider,
  'apply/[step]': ApplicationStep,
  'apply/review': ApplicationReview,
  '(provider)/index': ProviderHome,
  '(provider)/profile': Profile,
  'work/settings/services': ServicesSettings,
  'work/settings/hours': HoursSettings,
  'work/settings/days-off': DaysOff,
}

const me = (activeRole: string, roles = [activeRole]) => ({
  userId: 'u1', phone: '+9779800000171', fullName: 'Ram Bahadur', preferredLanguage: 'en', status: 'Active', profileComplete: true,
  terms: { requiredVersions: {}, acceptanceRequired: false, ageConfirmed18: true }, restriction: null,
  roles: roles.map((role) => ({ role })), activeRole,
})
const steps = ['personal', 'documents', 'services', 'rates', 'areas', 'availability']
const application = (overrides: Record<string, unknown> = {}, data: Record<string, unknown> = {}) => ({
  applicationId: 'a1', type: 'Individual', status: 'Draft', currentStep: 'personal', providerId: 'p1', companyId: null,
  previousApplicationId: null, steps: steps.map((step) => ({ step, state: 'Missing' })), submittedAtUtc: null, decision: null,
  reapplyAllowedFromUtc: null, isReReview: false, history: [], providerAgreementVersion: '2026.1',
  data: { personal: null, documents: [], services: [], experienceYears: null, rates: [], wardIds: [], weekly: [], company: null, ...data },
  ...overrides,
})
const mine = (status = 'Draft') => ({ body: { items: [{ applicationId: 'a1', type: 'Individual', status, currentStep: 'personal', submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } })
const tokens = { body: { accessToken: 'access-2', accessTokenExpiresAtUtc: new Date(Date.now() + 900_000).toISOString(), refreshToken: 'refresh-2' } }

beforeEach(async () => {
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  calls = []
  session.reset()
  fakeApi({})
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
})

it('starting as an individual worker grants the role, switches to it and opens the first step', async () => {
  fakeApi({
    'GET /auth/me': [{ body: me('Customer') }, { body: me('IndividualWorker', ['Customer', 'IndividualWorker']) }],
    'GET /provider-applications/me': [{ body: { items: [], pendingInvitation: null } }, mine()],
    'POST /provider-applications': { body: application(), etag: '"1"' },
    'PUT /auth/me/active-role': tokens,
    'GET /provider-applications/a1': { body: application(), etag: '"1"' },
  })
  await renderRouter(routes, { initialUrl: '/not-provider', wrapper })
  expect(await screen.findByText('Work with us')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('apply-type-Company'))
  await fireEvent.press(screen.getByTestId('apply-type-Individual'))
  await fireEvent.press(screen.getByTestId('start-application'))

  expect(await screen.findByText('Personal details', {}, { timeout: 4000 })).toBeTruthy()
  expect(sent('POST', '/provider-applications')[0].body).toEqual({ type: 'Individual' })
  expect(sent('PUT', '/auth/me/active-role')[0].body).toEqual({ role: 'IndividualWorker' })
  expect(screen.getByText('Step 1 of 6')).toBeTruthy()
})

it('personal details: nothing is sent while fields are missing; a filled step saves with its version and moves on', async () => {
  const filled = {
    personal: { legalFullName: 'Ram Bahadur Thapa', dateOfBirth: '1995-04-10', gender: 'Male', photo: { fileId: 'f-photo' },
      addressText: 'Near the temple', homeWardId: 8174, emergencyContactName: 'Sita Thapa', emergencyContactPhone: '+9779811111111',
      emergencyContactRelation: 'Sister' },
  }
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider-applications/me': mine(),
    'GET /provider-applications/a1': [{ body: application(), etag: '"1"' }],
    'PUT /provider-applications/a1/personal': { body: application({}, filled), etag: '"2"' },
  })
  await renderRouter(routes, { initialUrl: '/apply/personal', wrapper })
  expect(await screen.findByText('Personal details')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('save-next'))
  expect((await screen.findAllByText('This is required.')).length).toBeGreaterThanOrEqual(5)
  expect(sent('PUT', '/provider-applications/a1/personal')).toHaveLength(0)

  // The same step with everything saved before: Save and continue sends it all back.
  queryClient.setQueryData(['applications', 'a1'], { data: application({}, filled), etag: '"1"' })
  await renderRouter(routes, { initialUrl: '/apply/personal', wrapper })
  expect(await screen.findByDisplayValue('Ram Bahadur Thapa')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('save-next'))
  await waitFor(() => expect(sent('PUT', '/provider-applications/a1/personal')).toHaveLength(1))
  const put = sent('PUT', '/provider-applications/a1/personal')[0]
  expect(put.headers['If-Match']).toBe('"1"')
  expect(put.body).toEqual({
    legalFullName: 'Ram Bahadur Thapa', dateOfBirth: '1995-04-10', gender: 'Male', photoUploadId: 'f-photo', addressText: 'Near the temple',
    homeWardId: 8174, emergencyContactName: 'Sita Thapa', emergencyContactPhone: '9811111111', emergencyContactRelation: 'Sister',
  })
  expect(await screen.findByText('Identity check')).toBeTruthy()
})

it('ID documents need both sides, a selfie, the number, the district and consent', async () => {
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider-applications/me': mine(),
    'GET /provider-applications/a1': { body: application(), etag: '"1"' },
  })
  await renderRouter(routes, { initialUrl: '/apply/documents', wrapper })
  expect(await screen.findByText('Step 2 of 6')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('save-next'))
  expect(await screen.findByText('Please agree so we can check your documents.')).toBeTruthy()
  expect(screen.getAllByText('This is required.').length).toBeGreaterThanOrEqual(4)
  expect(calls.filter((c) => c.method === 'PUT')).toHaveLength(0)
})

it('rates must be inside the allowed range; quote-only services need none', async () => {
  const data = { services: [{ serviceId: 's1', name: 'Tap repair' }, { serviceId: 's2', name: 'Bathroom refit' }] }
  const service = (id: string, name: string, mode: string) => ({ body: {
    serviceId: id, name, bookingMode: mode, priceBasis: mode === 'Quotation' ? null : 'Fixed', unitName: null, minHours: null,
    minPrice: mode === 'Quotation' ? null : 500, maxPrice: mode === 'Quotation' ? null : 1500, visitFee: null, category: { categoryId: 'c1', name: 'Plumbing' },
  } })
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider-applications/me': mine(),
    'GET /provider-applications/a1': { body: application({}, data), etag: '"3"' },
    'GET /catalog/services/s1': service('s1', 'Tap repair', 'FixedPrice'),
    'GET /catalog/services/s2': service('s2', 'Bathroom refit', 'Quotation'),
    'PUT /provider-applications/a1/rates': { body: application({}, data), etag: '"4"' },
  })
  await renderRouter(routes, { initialUrl: '/apply/rates', wrapper })
  expect(await screen.findByText('Price set by quote for each job.')).toBeTruthy()
  await fireEvent.changeText(screen.getByTestId('rate-s1'), '2000')
  await fireEvent.press(screen.getByTestId('save-draft'))
  expect(await screen.findByText(/Must be between Rs\. 500 and Rs\. 1,500/)).toBeTruthy()
  expect(sent('PUT', '/provider-applications/a1/rates')).toHaveLength(0)

  await fireEvent.changeText(screen.getByTestId('rate-s1'), '900')
  await fireEvent.press(screen.getByTestId('save-draft'))
  expect(await screen.findByText('Saved. You can come back to it any time.')).toBeTruthy()
  expect(sent('PUT', '/provider-applications/a1/rates')[0].body).toEqual({ rates: [{ serviceId: 's1', rate: 900 }] })
})

it('hours: at least one working time; the week is sent as set', async () => {
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider-applications/me': mine(),
    'GET /provider-applications/a1': { body: application(), etag: '"5"' },
    'PUT /provider-applications/a1/availability': { body: application(), etag: '"6"' },
  })
  await renderRouter(routes, { initialUrl: '/apply/availability', wrapper })
  expect(await screen.findByText('Step 6 of 6')).toBeTruthy()
  for (const day of ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday']) await fireEvent.press(screen.getByText(day))
  await fireEvent.press(screen.getByTestId('save-draft'))
  expect(await screen.findByText('Add at least one working time in the week.')).toBeTruthy()

  await fireEvent.press(screen.getByText('Monday'))
  await fireEvent.press(screen.getByTestId('day-1-0-from'))
  await fireEvent.press(screen.getByTestId('day-1-0-from-04:00'))
  await fireEvent.press(screen.getByTestId('save-next'))
  await waitFor(() => expect(sent('PUT', '/provider-applications/a1/availability')).toHaveLength(1))
  const weekly = (sent('PUT', '/provider-applications/a1/availability')[0].body as { weekly: { dayOfWeek: number; ranges: unknown[] }[] }).weekly
  expect(weekly.filter((d) => d.ranges.length > 0)).toEqual([{ dayOfWeek: 1, ranges: [{ start: '04:00', end: '17:00' }] }])
})

it('review: sending needs every step done and the confirmation, then shows that it is being checked', async () => {
  const done = application({ steps: steps.map((step) => ({ step, state: 'Complete' })) })
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider-applications/me': mine(),
    'GET /provider-applications/a1': [{ body: done, etag: '"7"' }, { body: { ...done, status: 'Submitted', submittedAtUtc: '2026-12-22T05:00:00Z' }, etag: '"8"' }],
    'POST /provider-applications/a1/submit': { body: { ...done, status: 'Submitted' } },
  })
  await renderRouter(routes, { initialUrl: '/apply/review', wrapper })
  expect(await screen.findByText('Send for checking')).toBeTruthy()
  expect(screen.getByTestId('send-application')).toBeDisabled()
  await fireEvent.press(screen.getByTestId('confirm-true'))
  await fireEvent.press(screen.getByTestId('send-application'))
  await fireEvent.press(screen.getByTestId('confirm-yes'))
  expect(await screen.findByText('We’re checking your application')).toBeTruthy()
  expect(sent('POST', '/provider-applications/a1/submit')[0].body).toEqual({ providerAgreementVersion: '2026.1', confirmInformationTrue: true })
  expect(screen.queryByTestId('send-application')).toBeNull()
})

it('home and profile show the application until it is approved', async () => {
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider-applications/me': mine('ChangesRequested'),
    'GET /provider-applications/a1': { body: application({ status: 'ChangesRequested', steps: steps.map((step, i) => ({ step, state: i < 2 ? 'Complete' : 'Missing' })) }), etag: '"1"' },
  })
  await renderRouter(routes, { initialUrl: '/', wrapper })
  expect(await screen.findByText('Our team asked for a few changes.')).toBeTruthy()
  expect(screen.getByText('2 of 6 steps done')).toBeTruthy()
  expect(calls.some((c) => c.path.startsWith('/provider/duty'))).toBe(false)

  await renderRouter(routes, { initialUrl: '/profile', wrapper })
  expect(await screen.findByTestId('application-card')).toBeTruthy()
  expect(calls.some((c) => c.path === '/provider/profile')).toBe(false)
})

const profile = {
  providerId: 'p1', type: 'Individual', displayName: 'Hari T.', status: 'Active', photo: null, bioEn: 'Plumber', bioNe: null,
  memberSince: '2026-01-01', ratingAverage: 4.5, ratingCount: 6, completedJobCount: 12, badges: [], isOnDuty: false,
  bookability: { isBookable: false, reasons: ['OffDuty', 'NoHours'], outOfRangeServiceCount: 1 }, openApplication: null,
}
const approved = { body: { items: [{ applicationId: 'a1', type: 'Individual', status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } }

it('profile: what stops bookings, with a way to fix each, and the about text saved with its version', async () => {
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider-applications/me': approved,
    'GET /provider/profile': { body: profile, etag: '"p1"' },
    'PUT /provider/profile': { body: { ...profile, bioEn: 'Plumber for 8 years' }, etag: '"p2"' },
  })
  await renderRouter(routes, { initialUrl: '/profile', wrapper })
  expect(await screen.findByText('Customers can’t book you right now:')).toBeTruthy()
  expect(screen.getByTestId('bookability')).toHaveTextContent(/You are off duty.*No working hours are set.*1 rate is outside/)
  expect(screen.getAllByText('Fix this')).toHaveLength(3)
  expect(screen.getByTestId('menu-services')).toBeTruthy()

  await fireEvent.changeText(screen.getByTestId('bio-en'), 'Plumber for 8 years')
  await fireEvent.press(screen.getByTestId('about-save'))
  await waitFor(() => expect(sent('PUT', '/provider/profile')).toHaveLength(1))
  expect(sent('PUT', '/provider/profile')[0].headers['If-Match']).toBe('"p1"')
  expect(sent('PUT', '/provider/profile')[0].body).toEqual({ photoUploadId: null, removePhoto: false, bioEn: 'Plumber for 8 years', bioNe: null })
  expect(await screen.findByText('Saved.')).toBeTruthy()
})

it('services: a rate outside the range is refused; a service can be removed', async () => {
  const offered = (id: string, name: string, rate: number | null, mode = 'FixedPrice') => ({
    serviceId: id, name, category: { categoryId: 'c1', name: 'Plumbing', commissionPercent: 10 }, bookingMode: mode,
    priceBasis: mode === 'Quotation' ? null : 'Fixed', unitName: null, minHours: null, minPrice: mode === 'Quotation' ? null : 500,
    maxPrice: mode === 'Quotation' ? null : 1500, visitFee: null, feeDisclosure: null, rate, rateStatus: 'Active', isActive: true,
  })
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider/services': { body: { experienceYears: 5, items: [offered('s1', 'Tap repair', 700), offered('s2', 'Bathroom refit', null, 'Quotation')] }, etag: '"s1"' },
    'PUT /provider/services': { body: { experienceYears: 5, items: [offered('s1', 'Tap repair', 800)] }, etag: '"s2"' },
  })
  await renderRouter(routes, { initialUrl: '/work/settings/services', wrapper })
  expect(await screen.findByDisplayValue('700')).toBeTruthy()
  await fireEvent.changeText(screen.getByTestId('rate-s1'), '100')
  await fireEvent.press(screen.getByTestId('settings-save'))
  expect(await screen.findByText(/Must be between Rs\. 500 and Rs\. 1,500/)).toBeTruthy()
  expect(sent('PUT', '/provider/services')).toHaveLength(0)

  await fireEvent.changeText(screen.getByTestId('rate-s1'), '800')
  await fireEvent.press(screen.getByText('Remove Bathroom refit'))
  await fireEvent.press(screen.getByTestId('settings-save'))
  await waitFor(() => expect(sent('PUT', '/provider/services')).toHaveLength(1))
  expect(sent('PUT', '/provider/services')[0].body).toEqual({ services: [{ serviceId: 's1', rate: 800 }], experienceYears: 5 })
  expect(sent('PUT', '/provider/services')[0].headers['If-Match']).toBe('"s1"')
})

it('a team member can follow the company hours, and sees only hours and days off on Profile', async () => {
  fakeApi({
    'GET /auth/me': { body: me('CompanyMember') },
    'GET /provider-applications/me': { body: { items: [{ applicationId: 'a2', type: 'Member', status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } },
    'GET /provider/availability': { body: { scope: 'Self', followsCompanyHours: false, weekly: [{ dayOfWeek: 0, ranges: [{ start: '10:00', end: '16:00' }] }] }, etag: '"h1"' },
    'PUT /provider/availability': { body: { scope: 'Self', followsCompanyHours: true, weekly: [] }, etag: '"h2"' },
  })
  await renderRouter(routes, { initialUrl: '/profile', wrapper })
  expect(await screen.findByText('Your company manages its public profile. Here you set your own hours and days off.')).toBeTruthy()
  expect(screen.queryByTestId('menu-services')).toBeNull()

  await renderRouter(routes, { initialUrl: '/work/settings/hours', wrapper })
  await fireEvent.press(await screen.findByTestId('follow-company'))
  expect(screen.queryByText('Sunday')).toBeNull()
  await fireEvent.press(screen.getByTestId('settings-save'))
  await waitFor(() => expect(sent('PUT', '/provider/availability')).toHaveLength(1))
  expect(sent('PUT', '/provider/availability')[0].body).toEqual({ weekly: null, followCompanyHours: true })
})

it('days off: a first day and how many days; bookings already on those days are pointed out', async () => {
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider/days-off': [{ body: { items: [] } }, { body: { items: [{ dayOffId: 'd1', localDate: '2027-01-05', note: 'Festival' }] } }],
    'POST /provider/days-off': { body: { items: [], overlappingBookingCount: 2 } },
  })
  await renderRouter(routes, { initialUrl: '/work/settings/days-off', wrapper })
  expect(await screen.findByText('No days off planned.')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('off-add'))
  expect(await screen.findByText('Choose the first day off.')).toBeTruthy()

  const { addDays, nepalToday } = jest.requireActual('../lib/format')
  const first = addDays(nepalToday(), 3)
  await fireEvent.press(screen.getByTestId('off-from'))
  await fireEvent.press(screen.getByTestId(`off-from-${first}`))
  await fireEvent.press(screen.getByTestId('off-count'))
  await fireEvent.press(screen.getByTestId('off-count-3'))
  await fireEvent.changeText(screen.getByTestId('off-note'), 'Festival')
  await fireEvent.press(screen.getByTestId('off-add'))
  expect(await screen.findByText(/You have 2 bookings on these days/)).toBeTruthy()
  expect(sent('POST', '/provider/days-off')[0].body).toEqual({ scope: 'Self', fromDate: first, toDate: addDays(first, 2), note: 'Festival' })
  expect(await screen.findByText('Festival')).toBeTruthy()
})
