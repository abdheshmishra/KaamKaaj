import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import type { ReactNode } from 'react'
import { Text } from 'react-native'
import { session } from '../api/session'
import ProviderHome from '../app/(provider)/index'
import Jobs from '../app/(provider)/jobs'
import Assign from '../app/work/job/[bookingId]/assign'
import JobScreen from '../app/work/job/[bookingId]/index'
import SubmitWork from '../app/work/job/[bookingId]/submit'
import RequestScreen from '../app/work/request/[requestId]/index'
import RequestQuote from '../app/work/request/[requestId]/quote'
import { Linking } from 'react-native'
import { mapsUrl } from '../lib/maps'

// Step 7.4: the provider app — home and duty, job lists, accept / turn down, the job steps with codes, handing in
// work, answering a quote request and a company admin choosing a team member — with the real screens and a fake API.
type Reply = { status?: number; body?: unknown; etag?: string }
type Call = { method: string; path: string; body: unknown; headers: Record<string, string> }

const response = (status: number, body: unknown, etag?: string) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: (h: string) => (h === 'ETag' ? etag ?? null : null) } }) as unknown as Response

let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}

let calls: Call[] = []
/** Answers "METHOD /path" from the table (query strings ignored), 404 for anything else; records every call. */
function fakeApi(table: Record<string, Reply | Reply[]>) {
  const used: Record<string, number> = {}
  const fetchMock = jest.fn(async (url: string, init?: RequestInit) => {
    const method = init?.method ?? 'GET'
    const [path, query] = url.replace(/^.*\/api\/v1/, '').split('?')
    calls.push({ method, path: query ? `${path}?${query}` : path, body: init?.body ? JSON.parse(String(init.body)) : undefined,
      headers: (init?.headers ?? {}) as Record<string, string> })
    const key = `${method} ${path}`
    const entry = table[`${key}?${query}`] ?? table[key]
    // A list of replies answers each call in turn, then repeats the last.
    const reply = Array.isArray(entry) ? entry[Math.min((used[key] = (used[key] ?? -1) + 1), entry.length - 1)] : entry
    return reply ? response(reply.status ?? 200, reply.body ?? {}, reply.etag) : response(404, { title: 'Not found' })
  })
  Object.defineProperty(globalThis, 'fetch', { value: fetchMock, writable: true, configurable: true })
}
const sent = (method: string, path: string) => calls.filter((c) => c.method === method && c.path === path)

const routes = {
  '(provider)/index': ProviderHome,
  '(provider)/jobs': Jobs,
  'work/job/[bookingId]/index': JobScreen,
  'work/job/[bookingId]/submit': SubmitWork,
  'work/job/[bookingId]/assign': Assign,
  'work/request/[requestId]/index': RequestScreen,
  'work/request/[requestId]/quote': RequestQuote,
  'work/team': () => <Text>Team screen</Text>,
}

const me = (activeRole: string) => ({
  userId: 'u1', phone: '+9779800000102', fullName: 'Hari Thapa', preferredLanguage: 'en', status: 'Active', profileComplete: true,
  terms: { requiredVersions: {}, acceptanceRequired: false, ageConfirmed18: true }, restriction: null,
  roles: [{ role: activeRole }], activeRole,
})
const job = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'b1', bookingNumber: 'WM-1001', bookingType: 'FixedPrice', status: 'Requested', allowedActions: ['accept', 'reject'],
  service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-23T04:15:00Z', slotEndUtc: '2026-12-23T06:15:00Z',
  address: { text: null, municipality: 'Sample Metro', wardNo: 4, latitude: null, longitude: null },
  customer: { firstName: 'Asha', phone: null }, description: 'Kitchen tap drips', photos: [], member: null,
  assignDueAtUtc: null, assignmentOverdue: false,
  priceSummary: { baseAmount: 650, currentTotal: 650, visitFee: 200, commissionPercent: 10, estimatedNet: 585 },
  paymentMethod: 'Cash', cancellation: null, responseDueAtUtc: '2099-01-01T00:00:00Z', ...overrides,
})
const listItem = (n: string, status: string) => ({
  kind: 'booking', publicId: n, bookingNumber: n, bookingType: 'FixedPrice', status, origin: 'Direct', service: { publicId: 's1', name: 'Tap repair' },
  area: { municipality: 'Sample Metro', wardNo: 4 }, customer: { firstName: 'Asha' }, slotStartUtc: '2026-12-23T04:15:00Z', amount: 650,
  responseDueAtUtc: null, visitFeeToCollect: false, allowedActions: [], member: null, needsAction: null,
})
const page = (items: unknown[], extra: Record<string, unknown> = {}) => ({ items, nextCursor: null, onDuty: true, jobRequests: null, ...extra })
const jobRoutes = (d: ReturnType<typeof job>, role = 'IndividualWorker'): Record<string, Reply> => ({
  'GET /auth/me': { body: me(role) },
  [role === 'CompanyAdmin' ? 'GET /company/jobs/b1' : 'GET /provider/jobs/b1']: { body: d },
  'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
  'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: null } },
})
const summary = (status: string) => ({ body: { publicId: 'b1', bookingNumber: 'WM-1001', status, allowedActions: [] } })

beforeEach(async () => {
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  calls = []
  session.reset()
  fakeApi({})
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
})

it('home shows duty and counts, and going off duty sends the version it read', async () => {
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider-applications/me': { body: { items: [{ applicationId: 'a1', type: 'Individual', status: 'Approved', currentStep: null,
      submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } },
    'GET /provider/duty-status': { body: { scope: 'Individual', isOnDuty: true }, etag: '"v7"' },
    'PUT /provider/duty-status': { body: { scope: 'Individual', isOnDuty: false }, etag: '"v8"' },
    'GET /provider/jobs?view=inbox&limit=20': { body: page([listItem('WM-1', 'Requested')], {
      jobRequests: [{ publicId: 'r1', status: 'Open', service: { publicId: 's2', name: 'Bathroom refit' }, area: null, preferredFromUtc: null,
        preferredToUtc: null, budgetMax: null, preferredTimeOfDay: null, expiresAtUtc: null, myResponse: 'Pending' }] }) },
    'GET /provider/jobs?view=today&limit=20': { body: page([listItem('WM-2', 'Accepted')]) },
    'GET /provider/jobs?view=upcoming&limit=20': { body: page([]) },
  })
  await renderRouter(routes, { initialUrl: '/', wrapper })

  expect(await screen.findByText('You are on duty — new requests can reach you.')).toBeTruthy()
  await waitFor(() => expect(screen.getByTestId('tile-inbox')).toHaveTextContent(/^2/)) // one booking + one quote request
  expect(screen.getByTestId('tile-today')).toHaveTextContent(/^1/)
  expect(await screen.findByTestId('job-WM-2')).toHaveTextContent(/Tap repair.*Customer: Asha.*Rs\. 650/)

  await fireEvent.press(screen.getByTestId('duty-toggle'))
  expect(await screen.findByText('You are off duty — no new requests.')).toBeTruthy()
  expect(sent('PUT', '/provider/duty-status')[0].body).toEqual({ isOnDuty: false })
  expect(sent('PUT', '/provider/duty-status')[0].headers['If-Match']).toBe('"v7"')
})

it('jobs: a worker sees quote requests and booking requests; off duty the inbox says why it is empty', async () => {
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider/jobs?view=inbox&limit=20': { body: page([listItem('WM-1', 'Requested')], {
      jobRequests: [{ publicId: 'r1', status: 'Open', service: { publicId: 's2', name: 'Bathroom refit' }, area: { municipality: 'Sample Metro', wardNo: 3 },
        preferredFromUtc: null, preferredToUtc: null, budgetMax: 20000, preferredTimeOfDay: 'Any', expiresAtUtc: '2099-01-01T00:00:00Z', myResponse: 'Pending' }] }) },
    'GET /provider/jobs?view=past&limit=20': { body: page([], { onDuty: false }) },
  })
  await renderRouter(routes, { initialUrl: '/jobs', wrapper })
  expect(await screen.findByTestId('request-r1')).toHaveTextContent(/Bathroom refit.*Quote request.*Rs\. 20,000/)
  expect(screen.getByTestId('job-WM-1')).toHaveTextContent(/New request/)
  expect(screen.getByText('Quote requests')).toBeTruthy()
  expect(screen.getByText('Booking requests')).toBeTruthy()

  await fireEvent.press(screen.getByTestId('view-past'))
  expect(await screen.findByText('No past jobs yet.')).toBeTruthy()
})

it('a company member has no "New" tab: requests go to the company admin', async () => {
  fakeApi({ 'GET /auth/me': { body: me('CompanyMember') }, 'GET /provider/jobs?view=today&limit=20': { body: page([]) } })
  await renderRouter(routes, { initialUrl: '/jobs', wrapper })
  expect(await screen.findByText('No jobs today.')).toBeTruthy()
  expect(screen.queryByTestId('view-inbox')).toBeNull()
  expect(screen.getByTestId('view-upcoming')).toBeTruthy()
})

it('accepting asks first, then shows the address and phone', async () => {
  const accepted = job({ status: 'Accepted', allowedActions: ['start-travel', 'cancel'],
    address: { text: 'Near the temple, Sample Metro-4', municipality: 'Sample Metro', wardNo: 4, latitude: 27.678912, longitude: 85.316789 },
    customer: { firstName: 'Asha', phone: '+9779800000151' } })
  fakeApi({
    ...jobRoutes(job()),
    'GET /provider/jobs/b1': [{ body: job() }, { body: accepted }],
    'POST /bookings/b1/accept': summary('Accepted'),
  })
  await renderRouter(routes, { initialUrl: '/work/job/b1', wrapper })
  expect(await screen.findByText('The exact address shows after you accept.')).toBeTruthy()
  expect(screen.getByTestId('you-get')).toHaveTextContent(/Rs\. 585/)
  expect(screen.queryByTestId('open-in-maps')).toBeNull() // no pin before acceptance

  await fireEvent.press(screen.getByTestId('accept'))
  expect(sent('POST', '/bookings/b1/accept')).toHaveLength(0) // Asks "are you sure" first.
  await fireEvent.press(await screen.findByTestId('confirm-yes'))

  expect(await screen.findByText('Job accepted. The full address and the customer’s phone are now shown.')).toBeTruthy()
  expect(await screen.findByText('Near the temple, Sample Metro-4')).toBeTruthy()
  expect(screen.getByTestId('call-customer')).toHaveTextContent(/\+9779800000151/)
  const open = jest.spyOn(Linking, 'openURL').mockResolvedValue(undefined)
  await fireEvent.press(screen.getByTestId('open-in-maps'))
  await waitFor(() => expect(open).toHaveBeenCalledWith(mapsUrl({ latitude: 27.678912, longitude: 85.316789 })))
  open.mockRestore()
  expect(sent('POST', '/bookings/b1/accept')[0].headers['Idempotency-Key']).toBeTruthy()
})

it('turning down needs a reason, and "Other" needs a note', async () => {
  fakeApi({
    ...jobRoutes(job()),
    'GET /provider/jobs/b1': [{ body: job() }, { body: job({ status: 'Cancelled', allowedActions: [] }) }],
    'POST /bookings/b1/reject': summary('Cancelled'),
  })
  await renderRouter(routes, { initialUrl: '/work/job/b1', wrapper })
  await fireEvent.press(await screen.findByTestId('reject'))
  await fireEvent.press(screen.getByTestId('reject-send'))
  expect(await screen.findByText('This is required.')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('reason-other'))
  await fireEvent.press(screen.getByTestId('reject-send'))
  expect(sent('POST', '/bookings/b1/reject')).toHaveLength(0)
  await fireEvent.changeText(screen.getByTestId('reason-note'), 'Away that week')
  await fireEvent.press(screen.getByTestId('reject-send'))

  expect(await screen.findByText('You turned down this request. The customer has been told.')).toBeTruthy()
  expect(sent('POST', '/bookings/b1/reject')[0].body).toEqual({ reasonCode: 'other', note: 'Away that week' })
})

it('the arrival code: a wrong code says how many tries are left; Nepali digits are sent as 0–9', async () => {
  const onTheWay = job({ status: 'WorkerEnRoute', allowedActions: ['verify-arrival', 'cancel'] })
  fakeApi({
    ...jobRoutes(onTheWay),
    'GET /provider/jobs/b1': [{ body: onTheWay }, { body: job({ status: 'Arrived', allowedActions: ['start-work'] }) }],
    'POST /bookings/b1/verify-arrival': [
      { status: 422, body: { code: 'OTP_INVALID', title: 'Wrong code', attemptsLeft: 4 } },
      summary('Arrived'),
    ],
  })
  await renderRouter(routes, { initialUrl: '/work/job/b1', wrapper })
  await fireEvent.changeText(await screen.findByTestId('code'), '12')
  await fireEvent.press(screen.getByTestId('check-code'))
  expect(await screen.findByText('Enter the 6-digit code.')).toBeTruthy()
  expect(sent('POST', '/bookings/b1/verify-arrival')).toHaveLength(0)

  await fireEvent.changeText(screen.getByTestId('code'), '111111')
  await fireEvent.press(screen.getByTestId('check-code'))
  expect(await screen.findByText('Wrong code — 4 tries left.')).toBeTruthy()

  await fireEvent.changeText(screen.getByTestId('code'), '७३५८३९')
  await fireEvent.press(screen.getByTestId('check-code'))
  expect(await screen.findByTestId('start-work')).toBeTruthy()
  expect(sent('POST', '/bookings/b1/verify-arrival')[1].body).toEqual({ code: '735839' })
})

it('hands in work only with a photo or notes, then tells the job screen', async () => {
  const working = job({ status: 'InProgress', allowedActions: ['submit-work'] })
  fakeApi({
    ...jobRoutes(working),
    'GET /provider/jobs/b1': [{ body: working }, { body: working }, { body: job({ status: 'WorkSubmitted', allowedActions: ['verify-completion'] }) }],
    'POST /bookings/b1/submit-work': summary('WorkSubmitted'),
  })
  const r = await renderRouter(routes, { initialUrl: '/work/job/b1', wrapper })
  await fireEvent.press(await screen.findByTestId('submit-work'))
  await waitFor(() => expect(r.getPathname()).toBe('/work/job/b1/submit'))

  await fireEvent.press(await screen.findByTestId('send-work'))
  expect(await screen.findByText('Add at least one photo, or notes of at least 10 characters.')).toBeTruthy()
  await fireEvent.changeText(screen.getByTestId('notes'), 'Replaced the washer and tested.')
  await fireEvent.press(screen.getByTestId('send-work'))
  await fireEvent.press(await screen.findByTestId('confirm-yes'))

  await waitFor(() => expect(r.getPathname()).toBe('/work/job/b1'))
  expect(await screen.findByText('Work handed in. The customer now checks it.')).toBeTruthy()
  expect(sent('POST', '/bookings/b1/submit-work')[0].body).toEqual({ photoUploadIds: [], notes: 'Replaced the washer and tested.' })
})

it('a company admin gives the job to a member who can take jobs', async () => {
  const accepted = job({ status: 'Accepted', allowedActions: ['assign', 'cancel'], assignDueAtUtc: '2026-12-23T02:15:00Z' })
  const member = (id: string, name: string, ready: boolean) => ({
    memberId: `m-${id}`, userId: id, fullName: name, phone: '+97798000001', memberRole: 'CompanyMember', isOwner: false, isMe: false,
    status: 'Active', kycStatus: ready ? 'Approved' : 'NotStarted', canBeAssigned: ready, isOnDuty: true, dayOffToday: false,
    upcomingJobCount: 0, completedJobCount: 0, joinedAtUtc: '2026-12-01T00:00:00Z', deactivatedAtUtc: null,
  })
  fakeApi({
    ...jobRoutes(accepted, 'CompanyAdmin'),
    'GET /company/jobs/b1': [{ body: accepted }, { body: accepted }, { body: accepted },
      { body: job({ status: 'Accepted', allowedActions: ['reassign'], member: { publicId: 'u-bikash', firstName: 'Bikash' } }) }],
    'GET /company/members': { body: { members: [member('u-sunita', 'Sunita K.', false), member('u-bikash', 'Bikash R.', true)], invitations: [] } },
    'POST /bookings/b1/assign': summary('Accepted'),
  })
  const r = await renderRouter(routes, { initialUrl: '/work/job/b1', wrapper })
  await fireEvent.press(await screen.findByTestId('assign'))
  await waitFor(() => expect(r.getPathname()).toBe('/work/job/b1/assign'))

  await fireEvent.press(await screen.findByTestId('assign-send'))
  expect(await screen.findByText('Choose a team member first.')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('member-u-sunita')) // Not ready: can't be picked.
  await fireEvent.press(screen.getByTestId('assign-send'))
  expect(sent('POST', '/bookings/b1/assign')).toHaveLength(0)
  await fireEvent.press(screen.getByTestId('member-u-bikash'))
  await fireEvent.press(screen.getByTestId('assign-send'))
  await fireEvent.press(await screen.findByTestId('confirm-yes'))

  await waitFor(() => expect(r.getPathname()).toBe('/work/job/b1'))
  expect(await screen.findByText('Team member chosen. They have been told.')).toBeTruthy()
  expect(sent('POST', '/bookings/b1/assign')[0].body).toEqual({ memberUserId: 'u-bikash' })
})

it('a quote checks its lines, shows the total, and needs a visit day before it is sent', async () => {
  const request = (overrides: Record<string, unknown> = {}) => ({
    publicId: 'r1', status: 'Open', service: { publicId: 's2', name: 'Bathroom refit' }, description: 'Replace the tiles', photos: [],
    area: { municipality: 'Sample Metro', wardNo: 3 }, customer: { firstName: 'Asha' }, preferredFromUtc: null, preferredToUtc: null,
    preferredTimeOfDay: 'Any', budgetMin: null, budgetMax: 20000, expiresAtUtc: '2099-01-01T00:00:00Z', inspectionFee: 500,
    myResponse: { response: 'Pending', quote: null, inspectionOffer: null }, allowedActions: ['submit-quote', 'offer-inspection', 'decline'], ...overrides,
  })
  const version = { quoteId: 'q1', versionNo: 1, status: 'Submitted', isExpired: false, items: [], subtotal: 9000, discount: 0, total: 9000,
    estimatedDuration: null, validUntilUtc: null, termsText: null, proposedSlotStartUtc: null, proposedSlotEndUtc: null,
    submittedAtUtc: '2026-12-22T00:00:00Z', decision: { decidedAtUtc: null, decidedByRole: null, channel: null } }
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider/job-requests/r1': [{ body: request() }, { body: request() },
      { body: request({ myResponse: { response: 'Quoted', quote: version, inspectionOffer: null }, allowedActions: ['revise-quote'] }) }],
    'POST /job-requests/r1/quotes': { body: version },
  })
  const r = await renderRouter(routes, { initialUrl: '/work/request/r1', wrapper })
  await fireEvent.press(await screen.findByTestId('create-quote'))
  await waitFor(() => expect(r.getPathname()).toBe('/work/request/r1/quote'))

  await fireEvent.press(await screen.findByTestId('send-quote'))
  expect(await screen.findByText('Please check the highlighted fields.')).toBeTruthy()
  await fireEvent.changeText(screen.getByTestId('line-0-description'), 'Fit new tiles')
  await fireEvent.changeText(screen.getByTestId('line-0-price'), '9000')
  expect(screen.getByTestId('quote-total')).toHaveTextContent('Rs. 9,000')
  await fireEvent.press(screen.getByTestId('send-quote'))
  // A quote request also proposes a visit day.
  expect(sent('POST', '/job-requests/r1/quotes')).toHaveLength(0)
})

it('declining a quote request needs no reason and says so afterwards', async () => {
  const request = {
    publicId: 'r1', status: 'Open', service: { publicId: 's2', name: 'Bathroom refit' }, description: 'Replace the tiles', photos: [],
    area: { municipality: 'Sample Metro', wardNo: 3 }, customer: { firstName: 'Asha' }, preferredFromUtc: null, preferredToUtc: null,
    preferredTimeOfDay: 'Any', budgetMin: null, budgetMax: null, expiresAtUtc: '2099-01-01T00:00:00Z', inspectionFee: null,
    myResponse: { response: 'Pending', quote: null, inspectionOffer: null }, allowedActions: ['submit-quote', 'decline'],
  }
  fakeApi({
    'GET /auth/me': { body: me('IndividualWorker') },
    'GET /provider/job-requests/r1': { body: request },
    'POST /job-requests/r1/decline': { body: {} },
  })
  await renderRouter(routes, { initialUrl: '/work/request/r1', wrapper })
  expect(await screen.findByText('The exact address shows after you accept.')).toBeTruthy()
  expect(screen.queryByTestId('offer-inspection')).toBeNull() // No inspection fee on this service.
  await fireEvent.press(screen.getByTestId('decline'))
  await fireEvent.press(await screen.findByTestId('decline-send'))
  expect(await screen.findByText('Marked as not interested.')).toBeTruthy()
  expect(sent('POST', '/job-requests/r1/decline')[0].body).toEqual({ reasonCode: null, note: null })
})
