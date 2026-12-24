import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe, tokens } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const challenge = {
  challengeId: 'c1', maskedPhone: '+977 98XX-XXX-X01', expiresAtUtc: '2099-01-01T00:05:00Z', resendAvailableAtUtc: '2000-01-01T00:00:00Z',
}
const dashboardView = { generatedAtUtc: '2026-12-24T06:00:00Z', needsAction: [], kpis: {}, activeByStatus: [] }

describe('staff sign-in (A-05)', () => {
  it('signs in with email and password, then the phone code, and opens the dashboard', async () => {
    const api = fakeApi({
      'POST /auth/staff/login': { body: challenge },
      'POST /auth/verify-otp': { body: tokens },
      'GET /auth/me': { body: staffMe() },
      'GET /admin/dashboard': { body: dashboardView },
    })
    const router = renderApp('/sign-in', { signedIn: false })
    const user = userEvent.setup()
    await user.type(screen.getByLabelText('Work email'), 'asha@example.test')
    await user.type(screen.getByLabelText('Password'), 'a-long-password')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(await screen.findByText('Sent to +977 98XX-XXX-X01')).toBeInTheDocument()
    expect(api.find('POST', '/auth/staff/login')[0].body).toEqual({ email: 'asha@example.test', password: 'a-long-password' })

    await user.type(screen.getByLabelText('Code'), '123456')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/')
    const verify = api.find('POST', '/auth/verify-otp')[0].body as Record<string, unknown>
    expect(verify).toMatchObject({ purpose: 'StaffLogin', challengeId: 'c1', code: '123456', app: 'AdminWeb' })
  })

  it('says when the email or password is wrong, and when too many attempts lock it', async () => {
    let attempt = 0
    fakeApi({
      'POST /auth/staff/login': () => (++attempt === 1
        ? { status: 422, body: { code: 'INVALID_CREDENTIALS', title: 'Wrong' } }
        : { status: 429, body: { code: 'TOO_MANY_REQUESTS' }, headers: { 'Retry-After': '900' } }),
    })
    renderApp('/sign-in', { signedIn: false })
    const user = userEvent.setup()
    await user.type(screen.getByLabelText('Work email'), 'asha@example.test')
    await user.type(screen.getByLabelText('Password'), 'wrong')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(await screen.findByText('Email or password is incorrect.')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Password'), 'wrong')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(await screen.findByText('Too many attempts. Try again in 15 minutes.')).toBeInTheDocument()
  })

  it('checks the fields before sending anything', async () => {
    const api = fakeApi({})
    renderApp('/sign-in', { signedIn: false })
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(screen.getByText('Enter your work email.')).toBeInTheDocument()
    expect(screen.getByText('Enter your password.')).toBeInTheDocument()
    expect(api.calls).toHaveLength(0)
  })

  it('sends signed-out visitors to sign-in and back to the screen they asked for', async () => {
    fakeApi({})
    const router = renderApp('/kyc?type=Company', { signedIn: false })
    await waitFor(() => expect(router.state.location.pathname).toBe('/sign-in'))
    expect(router.state.location.search).toBe(`?next=${encodeURIComponent('/kyc?type=Company')}`)
  })

  it('sets a password from the email link and never signs in', async () => {
    const api = fakeApi({
      'GET /auth/staff/password-links/tok1': { body: { purpose: 'SetUp', maskedEmail: 'as•••@example.test', expiresAtUtc: '2099-01-01T00:00:00Z', passwordMinLength: 12 } },
      'POST /auth/staff/password': { status: 204 },
    })
    renderApp('/password/tok1', { signedIn: false })
    const user = userEvent.setup()
    expect(await screen.findByRole('heading', { name: 'Set your password' })).toBeInTheDocument()
    await user.type(screen.getByLabelText('New password'), 'short')
    await user.type(screen.getByLabelText('Repeat the password'), 'other')
    await user.click(screen.getByRole('button', { name: 'Save password' }))
    expect(screen.getByText('Use at least 12 characters.')).toBeInTheDocument()
    expect(screen.getByText("The passwords don't match.")).toBeInTheDocument()

    await user.clear(screen.getByLabelText('New password'))
    await user.type(screen.getByLabelText('New password'), 'a-good-long-password')
    await user.clear(screen.getByLabelText('Repeat the password'))
    await user.type(screen.getByLabelText('Repeat the password'), 'a-good-long-password')
    await user.click(screen.getByRole('button', { name: 'Save password' }))
    expect(await screen.findByRole('heading', { name: 'Password saved' })).toBeInTheDocument()
    expect(api.find('POST', '/auth/staff/password')[0].body).toEqual({ token: 'tok1', newPassword: 'a-good-long-password' })
  })

  it('explains an expired link', async () => {
    fakeApi({ 'GET /auth/staff/password-links/old': { status: 404, body: { code: 'NOT_FOUND' } } })
    renderApp('/password/old', { signedIn: false })
    expect(await screen.findByRole('heading', { name: "This link can't be used" })).toBeInTheDocument()
  })
})
