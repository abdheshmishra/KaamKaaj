import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { i18n } from '../i18n'
import { fakeApi, me } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

afterEach(() => vi.unstubAllGlobals())

const address = {
  addressId: 'a1', label: 'Home', streetLandmark: 'Near the temple',
  ward: { wardId: 11, wardNo: 4, municipality: { municipalityId: 80001, name: 'Sample Metro' },
    district: { districtId: 8001, name: 'Sample District' }, isEnabled: true },
  hasPin: false, isDefault: true, etag: 'e1',
}

const areas = {
  'GET /geo/areas?level=Province&enabledOnly=true': { body: { items: [{ id: 801, name: 'Sample Province', nameEn: '' }] } },
  'GET /geo/areas?level=District&parentId=801&enabledOnly=true': { body: { items: [{ id: 8001, name: 'Sample District', nameEn: '' }] } },
  'GET /geo/areas?level=Municipality&parentId=8001&enabledOnly=true': { body: { items: [{ id: 80001, name: 'Sample Metro', nameEn: '' }] } },
  'GET /geo/areas?level=Ward&parentId=80001&enabledOnly=true': {
    body: { items: [{ id: 11, name: '4', nameEn: '', wardNo: 4, isEnabled: true }, { id: 12, name: '5', nameEn: '', wardNo: 5, isEnabled: true }] },
  },
}

describe('addresses (C-11)', () => {
  it('adds an address: single-choice areas are picked for you, then the ward and street', async () => {
    let saved = false
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      ...areas,
      'POST /me/addresses': () => { saved = true; return { status: 201, body: address } },
      'GET /me/addresses': () => ({ body: { items: saved ? [address] : [] } }),
    })
    const user = userEvent.setup()
    renderApp('/account/addresses/new', { signedIn: true })

    await waitFor(() => expect(screen.getByLabelText('Municipality')).toHaveValue('80001'))
    await user.click(screen.getByRole('button', { name: 'Save address' }))
    expect(screen.getByText('Choose your ward.')).toBeInTheDocument()

    await user.selectOptions(screen.getByLabelText('Ward'), '11')
    await user.type(screen.getByLabelText('Street, house or landmark'), 'Near the temple')
    await user.click(screen.getByRole('button', { name: 'Save address' }))

    expect(await screen.findByText('Address saved.')).toBeInTheDocument()
    expect(await screen.findByText('Sample Metro-4, Sample District')).toBeInTheDocument()
    const post = api.find('POST', '/me/addresses')[0]
    expect(post.body).toEqual({ label: 'Home', wardId: 11, streetLandmark: 'Near the temple', isDefault: false })
    expect(post.headers['Idempotency-Key']).toBeTruthy()
  })

  it('shows "no saved addresses" with a way to add one', async () => {
    fakeApi({ 'GET /auth/me': { body: me() }, 'GET /me/addresses': { body: { items: [] } } })
    renderApp('/account/addresses', { signedIn: true })
    expect(await screen.findByText('No saved addresses yet.')).toBeInTheDocument()
    expect(screen.getAllByRole('link', { name: 'Add address' }).length).toBeGreaterThan(0)
  })

  it('edits with the address version, so a change made elsewhere is not overwritten', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      ...areas,
      'GET /me/addresses/a1': { body: address },
      'PUT /me/addresses/a1': { status: 412, body: { code: 'PRECONDITION_FAILED' } },
    })
    renderApp('/account/addresses/a1/edit', { signedIn: true })
    const street = await screen.findByLabelText('Street, house or landmark')
    await userEvent.clear(street)
    await userEvent.type(street, 'Opposite the school')
    await userEvent.click(screen.getByRole('button', { name: 'Save address' }))

    expect(await screen.findByText(/This was changed somewhere else/)).toBeInTheDocument()
    expect(api.find('PUT', '/me/addresses/a1')[0].headers['If-Match']).toBe('"e1"')
  })

  it('asks before deleting, and deletes only after the second click', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /me/addresses': { body: { items: [address] } },
      'DELETE /me/addresses/a1': { status: 204 },
    })
    renderApp('/account/addresses', { signedIn: true })
    await userEvent.click(await screen.findByRole('button', { name: 'Delete Home' }))
    const confirm = screen.getByRole('group', { name: "Delete 'Home'? This can't be undone." })
    expect(api.find('DELETE', '/me/addresses/a1')).toHaveLength(0)

    await userEvent.click(within(confirm).getByRole('button', { name: 'Delete' }))
    expect(await screen.findByText('Address deleted.')).toBeInTheDocument()
    expect(api.find('DELETE', '/me/addresses/a1')).toHaveLength(1)
  })
})

describe('profile and account (C-12, C-28)', () => {
  it('saves name, email and language with the profile version', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /me/profile': {
        body: { fullName: 'Sita Sharma', email: null, phone: '+9779841234567', preferredLanguage: 'en' },
        headers: { ETag: '"p7"' },
      },
      'PUT /me/profile': { body: {} },
      'GET /auth/sessions': { body: { items: [] } },
    })
    renderApp('/account/profile', { signedIn: true })
    const save = await screen.findByRole('button', { name: 'Save changes' })
    expect(save).toBeDisabled() // Nothing changed yet.

    await userEvent.type(screen.getByLabelText('Email (optional)'), 'sita@example.com')
    await userEvent.selectOptions(screen.getByLabelText('Preferred language'), 'ne')
    await userEvent.click(save)

    await waitFor(() => expect(i18n.language).toBe('ne'))
    const put = api.find('PUT', '/me/profile')[0]
    expect(put.body).toEqual({ fullName: 'Sita Sharma', email: 'sita@example.com', preferredLanguage: 'ne' })
    expect(put.headers['If-Match']).toBe('"p7"')
  })

  it('lists signed-in devices and signs out another one', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /me/profile': { body: { fullName: 'Sita Sharma', phone: '+9779841234567', preferredLanguage: 'en' } },
      'GET /auth/sessions': {
        body: { items: [
          { sessionId: 's1', deviceName: 'Chrome (web)', isCurrent: true, lastSeenAtUtc: '2026-12-15T04:00:00Z' },
          { sessionId: 's2', deviceName: 'Phone app', isCurrent: false, lastSeenAtUtc: '2026-12-14T04:00:00Z' },
        ] },
      },
      'POST /auth/sessions/s2/revoke': { status: 204 },
    })
    renderApp('/account', { signedIn: true })
    expect(await screen.findByText('Sita Sharma')).toBeInTheDocument()
    expect(screen.getByText('+977 9841-234-567')).toBeInTheDocument()
    const buttons = await screen.findAllByRole('button', { name: 'Sign out' })
    expect(buttons).toHaveLength(1) // Not offered for this device: "Log out" does that.

    await userEvent.click(buttons[0])
    await waitFor(() => expect(api.find('POST', '/auth/sessions/s2/revoke')).toHaveLength(1))
    expect(api.find('POST', '/auth/sessions/s2/revoke')[0].headers['Idempotency-Key']).toBeTruthy()
  })

  it('logs out: tells the API and returns to the welcome page', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /me/profile': { body: { fullName: 'Sita Sharma', phone: '+9779841234567', preferredLanguage: 'en' } },
      'GET /auth/sessions': { body: { items: [] } },
      'POST /auth/logout': { status: 204 },
    })
    const router = renderApp('/account', { signedIn: true })
    await userEvent.click(await screen.findByRole('button', { name: 'Log out' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/welcome'))
    expect(api.find('POST', '/auth/logout')).toHaveLength(1)
    expect(await screen.findByRole('heading', { name: 'Welcome' })).toBeInTheDocument()
  })
})
