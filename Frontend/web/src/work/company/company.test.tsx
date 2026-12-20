import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'

afterEach(() => vi.unstubAllGlobals())

const admin = me({ roles: [{ role: 'Customer' }, { role: 'CompanyAdmin' }], activeRole: 'CompanyAdmin' })
const approved = {
  'GET /provider-applications/me': { body: { items: [{ applicationId: 'a0', type: 'Company', status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } },
}

function member(overrides: Record<string, unknown> = {}) {
  return {
    memberId: 'm1', userId: 'u1', fullName: 'Bikash Rai', phone: '+9779800000201', memberRole: 'Member', isOwner: false,
    status: 'Active', kycStatus: 'Approved', canBeAssigned: true, isOnDuty: true, dayOffToday: false,
    upcomingJobCount: 1, completedJobCount: 4, ratingAverageOnJobs: null, joinedAtUtc: '2026-12-01T00:00:00Z',
    deactivatedAtUtc: null, isMe: false, ...overrides,
  }
}
const me0 = member({ memberId: 'm0', userId: 'u0', fullName: 'Asha Shrestha', memberRole: 'CompanyAdmin', isOwner: true, isMe: true, kycStatus: 'NotStarted', canBeAssigned: false, upcomingJobCount: 0, completedJobCount: 0 })
const team = (extra: Record<string, unknown>[] = [], invitations: Record<string, unknown>[] = []) =>
  ({ body: { members: [me0, member(), ...extra], invitations } })

function job(overrides: Record<string, unknown> = {}) {
  return {
    publicId: 'b1', bookingNumber: 'WM-100', bookingType: 'FixedPrice', status: 'Assigned', allowedActions: ['assign', 'cancel'],
    service: { publicId: 's1', name: 'Tap repair' }, quantity: null,
    slotStartUtc: '2099-01-12T04:15:00Z', slotEndUtc: '2099-01-12T06:15:00Z',
    address: { text: 'Near the temple, Lalitpur Metro-3', municipality: 'Lalitpur Metro', wardNo: 3, latitude: null, longitude: null },
    customer: { firstName: 'Ram', phone: null }, description: null, photos: [], member: null,
    assignDueAtUtc: '2099-01-12T02:15:00Z', assignmentOverdue: false,
    priceSummary: { baseAmount: 500, currentTotal: 500, visitFee: null, commissionPercent: 10, estimatedNet: 450 },
    paymentMethod: 'Cash', cancellation: null, responseDueAtUtc: null, ...overrides,
  }
}

describe('team (CO-03, CO-04)', () => {
  it('lists members with ID check and readiness, and invitations', async () => {
    fakeApi({
      'GET /auth/me': { body: admin }, ...approved,
      'GET /company/members': team([member({ memberId: 'm2', userId: 'u2', fullName: 'Sunita KC', kycStatus: 'Submitted', canBeAssigned: false, upcomingJobCount: 0, completedJobCount: 0 })],
        [{ invitationId: 'i1', displayName: 'Hari', maskedPhone: '98XXXXX123', status: 'Pending', invitedAtUtc: '2026-12-19T00:00:00Z', expiresAtUtc: '2099-01-01T00:00:00Z' }]),
    })
    renderApp('/work/team', { signedIn: true })
    expect(await screen.findByText('Bikash Rai')).toBeInTheDocument()
    expect(screen.getByText('Can be given jobs')).toBeInTheDocument()
    expect(screen.getByText('1 upcoming · 4 done', { exact: false })).toBeInTheDocument()
    expect(screen.getAllByText('Can’t be given jobs until their ID is approved')).toHaveLength(2)
    expect(screen.getByText('ID check sent')).toBeInTheDocument()
    expect(screen.getByText('Hari')).toBeInTheDocument()
    // Owners and yourself can't be removed.
    expect(screen.getAllByRole('button', { name: 'Remove from team' })).toHaveLength(2)

    await userEvent.setup().click(screen.getByRole('tab', { name: 'Waiting for ID' }))
    expect(screen.queryByText('Bikash Rai')).not.toBeInTheDocument()
    expect(screen.getByText('Sunita KC')).toBeInTheDocument()
  })

  it('removing needs a reason, and a member with jobs is refused with the jobs listed', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: admin }, ...approved, 'GET /company/members': team(),
      'POST /company/members/m1/deactivate': { status: 409, body: { code: 'MEMBER_HAS_JOBS', detail: 'Has jobs', jobs: [{ publicId: 'b9', bookingNumber: 'WM-109' }] } },
    })
    renderApp('/work/team', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Remove from team' }))
    await user.click(screen.getAllByRole('button', { name: 'Remove from team' })[0])
    expect(screen.getByText('This is required.')).toBeInTheDocument()
    await user.type(screen.getByLabelText(/Why are they leaving/), 'Moved away')
    await user.click(screen.getAllByRole('button', { name: 'Remove from team' })[0])
    expect(screen.getByRole('alertdialog')).toHaveTextContent('Remove Bikash Rai from the team?')
    await user.click(screen.getAllByRole('button', { name: 'Remove from team' }).at(-1)!)

    expect(await screen.findByText(/still has jobs/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'WM-109' })).toHaveAttribute('href', '/work/jobs/b9')
    expect(api.find('POST', '/company/members/m1/deactivate')[0].body).toEqual({ reason: 'Moved away' })
  })

  it('invites by phone; an open invitation offers a new link', async () => {
    let calls = 0
    const api = fakeApi({
      'GET /auth/me': { body: admin }, ...approved, 'GET /company/members': team(),
      'POST /company/invitations': () => (++calls === 1
        ? { status: 409, body: { code: 'INVITATION_ALREADY_PENDING', detail: 'Pending' } }
        : { status: 201, body: { invitationId: 'i2', displayName: 'Gita', maskedPhone: '98XXXXX555', status: 'Pending', invitedAtUtc: '2026-12-20T00:00:00Z', expiresAtUtc: '2099-01-01T00:00:00Z' } }),
    })
    renderApp('/work/team/invite', { signedIn: true })
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Mobile number'), '123')
    await user.click(screen.getByRole('button', { name: 'Send invitation' }))
    expect(api.find('POST', '/company/invitations')).toHaveLength(0)
    await user.clear(screen.getByLabelText('Mobile number'))
    await user.type(screen.getByLabelText('Mobile number'), '9800000555')
    await user.type(screen.getByLabelText('Name (optional)'), 'Gita')
    await user.click(screen.getByRole('button', { name: 'Send invitation' }))
    expect(await screen.findByText(/already has an open invitation/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Send a new link' }))

    expect(await screen.findByText('Invitation sent by SMS.')).toBeInTheDocument()
    const sent = api.find('POST', '/company/invitations')
    expect(sent[0].body).toEqual({ phoneNumber: '9800000555', displayName: 'Gita', resend: false })
    expect(sent[1].body).toEqual({ phoneNumber: '9800000555', displayName: 'Gita', resend: true })
  })
})

describe('company jobs (CO-05, CO-06)', () => {
  it('the company inbox shows what needs doing', async () => {
    fakeApi({
      'GET /auth/me': { body: admin }, ...approved,
      'GET /company/jobs': { body: { items: [{ kind: 'booking', publicId: 'b1', bookingNumber: 'WM-100', bookingType: 'FixedPrice', status: 'Assigned', origin: 'Direct', service: { publicId: 's1', name: 'Tap repair' }, area: { municipality: 'Lalitpur Metro', wardNo: 3 }, customer: { firstName: 'Ram' }, slotStartUtc: '2099-01-12T04:15:00Z', amount: 500, responseDueAtUtc: null, visitFeeToCollect: false, allowedActions: ['assign'], member: null, needsAction: 'assignment-overdue' }], nextCursor: null } },
    })
    renderApp('/work/jobs?tab=needs-action', { signedIn: true })
    expect(await screen.findByText('Choose a team member now — time is nearly up')).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Needs action' })).toHaveAttribute('aria-selected', 'true')
  })

  it('assigning lists who can take the job, asks first and goes back to the job', async () => {
    let assigned = false
    const api = fakeApi({
      'GET /auth/me': { body: admin }, ...approved,
      'GET /company/jobs/b1': () => ({ body: assigned ? job({ status: 'Accepted', allowedActions: ['reassign', 'cancel'], member: { publicId: 'u1', firstName: 'Bikash' } }) : job() }),
      'GET /company/members': team([member({ memberId: 'm3', userId: 'u3', fullName: 'Ramesh Off', isOnDuty: false })]),
      'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: 500 } },
      'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
      'POST /bookings/b1/assign': () => { assigned = true; return { body: { publicId: 'b1', bookingNumber: 'WM-100', status: 'Accepted', allowedActions: [] } } },
    })
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('link', { name: 'Choose team member' }))

    expect(await screen.findByLabelText(/Ramesh Off/)).toBeDisabled()
    expect(screen.getByLabelText(/Asha Shrestha/)).toBeDisabled()
    await user.click(screen.getByRole('button', { name: 'Give them the job' }))
    expect(screen.getByText('Choose a team member first.')).toBeInTheDocument()
    await user.click(screen.getByLabelText(/Bikash Rai/))
    await user.click(screen.getByRole('button', { name: 'Give them the job' }))
    expect(screen.getByRole('alertdialog')).toHaveTextContent(/to Bikash Rai\?/)
    await user.click(screen.getAllByRole('button', { name: 'Give them the job' }).at(-1)!)

    expect(await screen.findByText('Team member chosen. They have been told.')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/assign')[0].body).toEqual({ memberUserId: 'u1' })
    expect(screen.getByRole('link', { name: 'Change team member' })).toHaveAttribute('href', '/work/jobs/b1/assign')
  })

  it('a refused member shows the server’s reason', async () => {
    fakeApi({
      'GET /auth/me': { body: admin }, ...approved,
      'GET /company/jobs/b1': { body: job() }, 'GET /company/members': team(),
      'POST /bookings/b1/assign': { status: 422, body: { code: 'MEMBER_NOT_ELIGIBLE', detail: 'No', reason: 'OUTSIDE_HOURS' } },
    })
    renderApp('/work/jobs/b1/assign', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByLabelText(/Bikash Rai/))
    await user.click(screen.getByRole('button', { name: 'Give them the job' }))
    await user.click(screen.getAllByRole('button', { name: 'Give them the job' }).at(-1)!)
    expect(await screen.findByText('That time is outside their working hours.')).toBeInTheDocument()
  })
})

describe('extra work a member asked for', () => {
  it('the admin reads the note and the price sent answers it', async () => {
    const flagged = job({ status: 'InProgress', allowedActions: ['submit-quote'], member: { publicId: 'u1', firstName: 'Bikash' },
      openExtraWorkFlags: [{ flagId: 'f1', note: 'Balcony needs cleaning too.', flaggedBy: 'Bikash', createdAtUtc: '2099-01-12T05:00:00Z' }] })
    const api = fakeApi({
      'GET /auth/me': { body: admin }, ...approved,
      'GET /company/jobs/b1': { body: flagged },
      'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: 500 } },
      'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
      'POST /bookings/b1/quotes': { status: 201, body: { quote: { quoteId: 'q1', versionNo: 1, status: 'Pending', total: 300, items: [] }, booking: {} } },
    })
    renderApp('/work/jobs/b1', { signedIn: true })
    expect(await screen.findByRole('heading', { name: 'Extra work asked for' })).toBeInTheDocument()
    expect(screen.getByText('Balcony needs cleaning too.')).toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('link', { name: 'Send a price for the extra work' }))
    expect(await screen.findByText(/Bikash: Balcony needs cleaning too./)).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/quotes')).toHaveLength(0)
  })
})

describe('joining a company (P-22)', () => {
  it('shows the company and the rules; signed-out visitors sign in first', async () => {
    fakeApi({
      'GET /company/invitations/tok1': { body: { status: 'Pending', companyTradeName: 'Clean Co', logo: null, badges: ['BusinessVerified'], invitedAtUtc: '2026-12-19T00:00:00Z', expiresAtUtc: '2099-01-01T00:00:00Z' } },
    })
    renderApp('/invite/tok1')
    expect(await screen.findByRole('heading', { name: 'Clean Co invited you to join their team' })).toBeInTheDocument()
    expect(screen.getByText('Your company can’t see your ID documents.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Sign in to join' })).toHaveAttribute('href', '/sign-in')
  })

  it('joining asks first, then switches to member mode for the ID check', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /company/invitations/tok1': { body: { status: 'Pending', companyTradeName: 'Clean Co', logo: null, badges: [], invitedAtUtc: null, expiresAtUtc: '2099-01-01T00:00:00Z' } },
      'POST /company/invitations/tok1/accept': { body: { membership: { companyId: 'c1', companyTradeName: 'Clean Co', memberRole: 'Member', status: 'Active', canBeAssigned: false }, applicationId: 'a1', roleGranted: 'CompanyMember' } },
      'PUT /auth/me/active-role': { body: { accessToken: 'access-2', accessTokenExpiresAtUtc: '2099-01-01T00:00:00Z' } },
    })
    renderApp('/invite/tok1', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Join the team' }))
    expect(screen.getByRole('alertdialog')).toHaveTextContent('Join Clean Co as a team member?')
    await user.click(screen.getAllByRole('button', { name: 'Join the team' }).at(-1)!)
    await vi.waitFor(() => expect(api.find('PUT', '/auth/me/active-role')[0]?.body).toEqual({ role: 'CompanyMember' }))
  })

  it('an expired link says to ask for a new one', async () => {
    fakeApi({ 'GET /company/invitations/old': { body: { status: 'Expired', companyTradeName: null, logo: null, badges: null, invitedAtUtc: null, expiresAtUtc: null } } })
    renderApp('/invite/old')
    expect(await screen.findByText(/has expired or was cancelled/)).toBeInTheDocument()
  })
})
