import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me, tokens } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const sent = {
  expiresAtUtc: new Date(Date.now() + 300_000).toISOString(),
  resendAvailableAtUtc: new Date(Date.now() + 60_000).toISOString(),
  codeLength: 6,
}

afterEach(() => vi.unstubAllGlobals())

describe('sign-in (A-01, A-02, A-03)', () => {
  it('a new customer signs in, finishes the profile and is asked for a first address', async () => {
    let profileDone = false
    const api = fakeApi({
      'POST /auth/send-otp': { status: 202, body: sent },
      'POST /auth/verify-otp': { body: tokens },
      'GET /auth/me': () => ({
        body: me(profileDone ? {} : {
          fullName: null, profileComplete: false, status: 'PendingProfile',
          terms: { requiredVersions: { TermsOfService: '1.0' }, acceptanceRequired: true, ageConfirmed18: false },
        }),
      }),
      'GET /me/profile': {
        body: { userId: 'u1', fullName: null, email: null, phone: '+9779841234567', preferredLanguage: 'en' },
        headers: { ETag: '"v1"' },
      },
      'PUT /me/profile': { body: {} },
      'POST /me/terms-acceptances': () => { profileDone = true; return { status: 201, body: {} } },
      'GET /geo/areas': { body: { items: [] } },
    })
    const router = renderApp('/sign-in')
    const user = userEvent.setup()

    await user.type(screen.getByLabelText('Mobile number'), '९८४१२३४५६७') // Devanagari digits are accepted.
    await user.click(screen.getByRole('button', { name: 'Send code' }))

    expect(await screen.findByText('Sent to +977 9841-234-567.')).toBeInTheDocument()
    expect(api.find('POST', '/auth/send-otp')[0].body).toMatchObject({ purpose: 'Login', phone: '9841234567' })
    expect(router.state.location.search).toBe('') // The number never goes into the URL.

    await user.type(screen.getByLabelText('6-digit code'), '123456') // Submits by itself on the 6th digit.

    expect(await screen.findByRole('heading', { name: 'Tell us about you' })).toBeInTheDocument()
    expect(api.find('POST', '/auth/verify-otp')[0].body).toMatchObject({ code: '123456', app: 'CustomerWeb' })

    const continueButton = screen.getByRole('button', { name: 'Continue' })
    expect(continueButton).toBeDisabled() // 18+ and terms are required.
    await user.type(screen.getByLabelText('Full name'), 'Sita Sharma')
    await user.click(screen.getByLabelText('I am 18 years or older'))
    await user.click(screen.getByLabelText('I agree to the Terms of service and Privacy policy'))
    await user.click(continueButton)

    expect(await screen.findByRole('heading', { name: 'Add your first address' })).toBeInTheDocument()
    const save = api.find('PUT', '/me/profile')[0]
    expect(save.body).toEqual({ fullName: 'Sita Sharma', email: null, preferredLanguage: 'en' })
    expect(save.headers['If-Match']).toBe('"v1"')
    const terms = api.find('POST', '/me/terms-acceptances')[0]
    expect(terms.body).toEqual({ acceptances: [{ documentType: 'TermsOfService', documentVersion: '1.0' }], ageConfirmed18: true })
    expect(terms.headers['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/)
  })

  it('refuses a number that is not a Nepal mobile number without calling the API', async () => {
    const api = fakeApi({})
    renderApp('/sign-in')
    await userEvent.type(screen.getByLabelText('Mobile number'), '01-4412345')
    await userEvent.click(screen.getByRole('button', { name: 'Send code' }))
    expect(screen.getByText(/Enter a 10-digit Nepal mobile number/)).toBeInTheDocument()
    expect(api.calls).toHaveLength(0)
  })

  it('says how many tries are left after a wrong code', async () => {
    fakeApi({
      'POST /auth/verify-otp': { status: 422, body: { code: 'OTP_INVALID', attemptsRemaining: 3 } },
    })
    renderApp('/sign-in/code', { state: { phone: '9841234567', ...sent } })
    await userEvent.type(screen.getByLabelText('6-digit code'), '000000')
    expect(await screen.findByText('Incorrect code. 3 attempts left.')).toBeInTheDocument()
  })

  it('shows the wait time when codes were asked for too often', async () => {
    fakeApi({
      'POST /auth/send-otp': { status: 429, body: { code: 'RATE_LIMITED' }, headers: { 'Retry-After': '125' } },
    })
    renderApp('/sign-in')
    await userEvent.type(screen.getByLabelText('Mobile number'), '9841234567')
    await userEvent.click(screen.getByRole('button', { name: 'Send code' }))
    expect(await screen.findByText('Too many requests. Try again in 2:05.')).toBeInTheDocument()
  })

  it('sends a returning customer back to the page that asked them to sign in', async () => {
    fakeApi({
      'POST /auth/verify-otp': { body: tokens },
      'GET /auth/me': { body: me() },
    })
    const router = renderApp('/sign-in/code', { state: { phone: '9841234567', from: '/bookings', ...sent } })
    await userEvent.type(screen.getByLabelText('6-digit code'), '123456')
    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings'))
    expect(await screen.findByRole('heading', { name: 'My bookings' })).toBeInTheDocument()
  })

  it('asks a signed-out visitor to sign in before showing their bookings', async () => {
    fakeApi({})
    const router = renderApp('/bookings')
    expect(await screen.findByText('Sign in to see your bookings.')).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/sign-in')
  })
})

describe('account status (A-06)', () => {
  it('a suspended account sees only the notice, with the reason from the server', async () => {
    fakeApi({ 'GET /auth/me': { body: me({ status: 'Suspended', restriction: { reason: 'Unpaid visit fee.' } }) } })
    const router = renderApp('/bookings', { signedIn: true })
    expect(await screen.findByRole('heading', { name: 'Your account is suspended' })).toBeInTheDocument()
    expect(screen.getByText('Unpaid visit fee.')).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/account-status')
  })

  it('a restricted account sees a banner on normal pages', async () => {
    fakeApi({
      'GET /auth/me': { body: me({ status: 'Restricted' }) },
      'GET /me/profile': { body: { fullName: 'Sita', phone: '+9779841234567', preferredLanguage: 'en' } },
      'GET /auth/sessions': { body: { items: [] } },
    })
    renderApp('/account', { signedIn: true })
    expect(await screen.findByText(/Your account is restricted/)).toBeInTheDocument()
  })
})
