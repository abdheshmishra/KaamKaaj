import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me, tokens } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

afterEach(() => vi.unstubAllGlobals())

const worker = (overrides: Record<string, unknown> = {}) =>
  me({ roles: [{ role: 'Customer' }, { role: 'IndividualWorker' }], activeRole: 'IndividualWorker', ...overrides })

/** An approved provider: the home shows duty and jobs, not the sign-up (step 6.2). */
const approved = { 'GET /provider-applications/me': { body: { items: [{ applicationId: 'a0', type: 'Individual', status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } } }
const job = (overrides: Record<string, unknown> = {}) => ({
  kind: 'booking', publicId: 'b1', bookingNumber: 'WM-10001', bookingType: 'FixedPrice', status: 'Requested',
  origin: 'Direct', service: { publicId: 's1', name: 'Tap repair' }, area: { municipality: 'Lalitpur', wardNo: 3 },
  customer: { firstName: 'Ram' }, slotStartUtc: '2026-12-18T02:15:00Z', amount: 800,
  responseDueAtUtc: '2026-12-17T06:00:00Z', visitFeeToCollect: false, allowedActions: ['accept', 'reject'],
  member: null, needsAction: null, ...overrides,
})
const page = (items: unknown[], extra: Record<string, unknown> = {}) =>
  ({ body: { items, nextCursor: null, onDuty: true, jobRequests: null, ...extra } })

describe('provider mode (D-076, step 6.1)', () => {
  it('a worker sees the provider home: duty, counts and today', async () => {
    fakeApi({
      ...approved,
      'GET /auth/me': { body: worker() },
      'GET /provider/duty-status': { body: { scope: 'Individual', isOnDuty: true }, headers: { ETag: '"d1"' } },
      'GET /provider/jobs?view=inbox&limit=20': page([job()], {
        jobRequests: [{ publicId: 'r1', status: 'Open', service: { publicId: 's2', name: 'Room painting' }, area: null,
          preferredFromUtc: null, preferredToUtc: null, budgetMax: null, preferredTimeOfDay: null, expiresAtUtc: null,
          myResponse: 'Pending' }],
      }),
      'GET /provider/jobs?view=today&limit=20': page([job({ publicId: 'b2', bookingNumber: 'WM-10002', status: 'Accepted' })]),
      'GET /provider/jobs?view=upcoming&limit=20': page([]),
    })
    renderApp('/work', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Namaste, Sita' })).toBeInTheDocument()
    expect(await screen.findByText(/You are on duty/)).toBeInTheDocument()
    expect(screen.getAllByText('Provider')[0]).toBeInTheDocument() // Mode badge in the header.
    const nav = screen.getAllByRole('navigation', { name: 'Main' })[0]
    expect(within(nav).getByRole('link', { name: 'Jobs' })).toHaveAttribute('href', '/work/jobs')
    // One booking request and one quote request are new.
    const newTile = await screen.findByRole('link', { name: /New/ })
    await waitFor(() => expect(newTile).toHaveTextContent('2'))
    expect(await screen.findByText(/WM-10002/)).toBeInTheDocument()
    expect(screen.getByText('Accepted')).toBeInTheDocument()
  })

  it('going off duty saves with the version the API sent', async () => {
    const api = fakeApi({
      ...approved,
      'GET /auth/me': { body: worker() },
      'GET /provider/duty-status': { body: { scope: 'Individual', isOnDuty: true }, headers: { ETag: '"d1"' } },
      'PUT /provider/duty-status': { body: { scope: 'Individual', isOnDuty: false }, headers: { ETag: '"d2"' } },
      'GET /provider/jobs': page([]),
    })
    renderApp('/work', { signedIn: true })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Go off duty' }))

    expect(await screen.findByRole('button', { name: 'Go on duty' })).toHaveAttribute('aria-pressed', 'false')
    expect(screen.getByRole('status')).toHaveTextContent('You are off duty')
    const put = api.find('PUT', '/provider/duty-status')[0]
    expect(put.body).toEqual({ isOnDuty: false })
    expect(put.headers['If-Match']).toBe('"d1"')
  })

  it('the jobs page lists new requests, and other tabs on request', async () => {
    fakeApi({
      ...approved,
      'GET /auth/me': { body: worker() },
      'GET /provider/jobs?view=inbox&limit=20': page([job()]),
      'GET /provider/jobs?view=past&limit=20': page([job({ publicId: 'b9', bookingNumber: 'WM-10009', status: 'Completed', responseDueAtUtc: null })]),
    })
    renderApp('/work/jobs', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByRole('tab', { name: 'New' })).toHaveAttribute('aria-selected', 'true')
    expect(await screen.findByText('Tap repair')).toBeInTheDocument()
    expect(screen.getByText('New request')).toBeInTheDocument()
    expect(screen.getByText(/Answer by/)).toBeInTheDocument()

    await user.click(screen.getByRole('tab', { name: 'Past' }))
    expect(await screen.findByText(/WM-10009/)).toBeInTheDocument()
    expect(screen.getByText('Completed')).toBeInTheDocument()
  })

  it('off duty, an empty inbox says why', async () => {
    fakeApi({
      ...approved,
      'GET /auth/me': { body: worker() },
      'GET /provider/jobs?view=inbox&limit=20': page([], { onDuty: false }),
    })
    renderApp('/work/jobs', { signedIn: true })
    expect(await screen.findByText('You are off duty, so new requests do not reach you.')).toBeInTheDocument()
  })

  it('team members have no New tab (their company hands out jobs)', async () => {
    fakeApi({
      ...approved,
      'GET /auth/me': { body: me({ roles: [{ role: 'Customer' }, { role: 'CompanyMember' }], activeRole: 'CompanyMember' }) },
      'GET /provider/jobs?view=today&limit=20': page([]),
    })
    renderApp('/work/jobs', { signedIn: true })
    expect(await screen.findByRole('tab', { name: 'Today' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.queryByRole('tab', { name: 'New' })).not.toBeInTheDocument()
    expect(await screen.findByText('No jobs today.')).toBeInTheDocument()
  })

  it('a customer who is also a provider switches mode from A-04', async () => {
    let active = 'Customer'
    const api = fakeApi({
      ...approved,
      'GET /auth/me': () => ({ body: worker({ activeRole: active }) }),
      'PUT /auth/me/active-role': (call) => { active = (call.body as { role: string }).role; return { body: tokens } },
      'GET /provider/duty-status': { body: { scope: 'Individual', isOnDuty: false }, headers: { ETag: '"d1"' } },
      'GET /provider/jobs': page([]),
    })
    const router = renderApp('/account/roles', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByText('Current')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Continue as Provider — individual' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/work'))
    expect(api.find('PUT', '/auth/me/active-role')[0].body).toEqual({ role: 'IndividualWorker' })
    expect(await screen.findByRole('button', { name: 'Go on duty' })).toBeInTheDocument()
  })

  it('customer pages in provider mode offer the switch back', async () => {
    let active = 'IndividualWorker'
    fakeApi({
      ...approved,
      'GET /auth/me': () => ({ body: worker({ activeRole: active }) }),
      'PUT /auth/me/active-role': (call) => { active = (call.body as { role: string }).role; return { body: tokens } },
      'GET /bookings': { body: { items: [], nextCursor: null } },
    })
    const router = renderApp('/bookings', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByRole('heading', { name: 'Switch to customer mode' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to my jobs' })).toHaveAttribute('href', '/work')
    await user.click(screen.getByRole('button', { name: 'Switch to customer mode' }))
    // Stays on the page that asked for the switch (KI-031).
    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings'))
    expect(await screen.findByText('No upcoming bookings.')).toBeInTheDocument()
  })

  it('someone with no provider role is told provider mode is not for them yet', async () => {
    fakeApi({ 'GET /auth/me': { body: me() } })
    renderApp('/work', { signedIn: true })
    expect(await screen.findByRole('heading', { name: 'This part is for providers' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Switch/ })).not.toBeInTheDocument()
  })

  it('signed-out visits to provider pages go to sign-in', async () => {
    fakeApi({})
    const router = renderApp('/work/jobs')
    await waitFor(() => expect(router.state.location.pathname).toBe('/sign-in'))
  })
})

describe('accounts without the Customer role (sample data)', () => {
  it('are never offered a switch to customer mode', async () => {
    fakeApi({ 'GET /auth/me': { body: me({ roles: [{ role: 'IndividualWorker' }], activeRole: 'IndividualWorker' }) } })
    renderApp('/bookings', { signedIn: true })
    expect(await screen.findByText('This page is for customers. Your account works in provider mode only.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Switch to customer mode' })).not.toBeInTheDocument()
  })

  it('see only roles they hold on A-04', async () => {
    fakeApi({ 'GET /auth/me': { body: me({ roles: [{ role: 'IndividualWorker' }], activeRole: 'IndividualWorker' }) } })
    renderApp('/account/roles', { signedIn: true })
    expect(await screen.findByText('Current')).toBeInTheDocument()
    expect(screen.queryByText('Customer')).not.toBeInTheDocument()
  })
})
