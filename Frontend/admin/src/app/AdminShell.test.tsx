import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const emptyQueue = { items: [], page: 1, pageSize: 20, totalCount: 0 }

describe('admin shell', () => {
  it('shows only the menu entries the staff member has permission for', async () => {
    fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['kyc.review'], fullName: 'Ram Reviewer' }) },
      'GET /admin/kyc-applications': { body: emptyQueue },
    })
    const router = renderApp('/')
    const menu = await screen.findByRole('complementary', { name: 'Main menu' })
    expect(await within(menu).findByRole('link', { name: /Verification queue/ })).toBeInTheDocument()
    expect(within(menu).queryByRole('link', { name: /Dashboard/ })).not.toBeInTheDocument()
    expect(within(menu).queryByRole('link', { name: /Categories/ })).not.toBeInTheDocument()
    // "/" without the dashboard permission opens the first screen they may use.
    expect(await screen.findByRole('heading', { name: 'Verification queue' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/kyc')
    expect(screen.getByText('Ram Reviewer')).toBeInTheDocument()
  })

  it('shows "You don\'t have access to this" for a screen opened by address without permission', async () => {
    const api = fakeApi({ 'GET /auth/me': { body: staffMe({ permissions: ['kyc.review'] }) } })
    renderApp('/catalog/pricing')
    expect(await screen.findByRole('heading', { name: "You don't have access to this" })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Go to dashboard' })).toBeInTheDocument()
    expect(api.find('GET', '/admin/pricing-rules')).toHaveLength(0)
  })

  it('gives a staff member whose permissions open no screen a friendly page', async () => {
    fakeApi({ 'GET /auth/me': { body: staffMe({ permissions: ['bookings.cancel'], activeRole: 'SupportAgent' }) } })
    renderApp('/')
    expect(await screen.findByRole('heading', { name: 'Nothing to show here yet' })).toBeInTheDocument()
    expect(screen.getByText('Support agent')).toBeInTheDocument()
  })

  it('logs out and returns to sign-in', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['kyc.review'] }) },
      'GET /admin/kyc-applications': { body: emptyQueue },
      'POST /auth/logout': { status: 204 },
    })
    const router = renderApp('/kyc')
    await screen.findByRole('heading', { name: 'Verification queue' })
    await userEvent.setup().click(screen.getByRole('button', { name: 'Log out' }))
    expect(await screen.findByRole('heading', { name: 'Staff sign in' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/sign-in')
    expect(api.find('POST', '/auth/logout')).toHaveLength(1)
  })

  it('shows a not-found page for an unknown address', async () => {
    fakeApi({ 'GET /auth/me': { body: staffMe() } })
    renderApp('/nowhere')
    expect(await screen.findByRole('heading', { name: "We couldn't find this page" })).toBeInTheDocument()
  })
})
