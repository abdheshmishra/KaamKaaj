import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const view = {
  generatedAtUtc: '2026-12-24T06:00:00Z',
  needsAction: [
    { key: 'pendingKyc', count: 3, split: { workers: 2, companies: 1, members: 0, idChanges: 0 }, oldestAgeMinutes: 1500, drillDown: { resource: 'kyc', query: {} } },
    { key: 'openFraudFlags', count: 0, split: null, oldestAgeMinutes: null, drillDown: { resource: 'fraud', query: {} } },
  ],
  kpis: {
    newUsers: { value: 13 }, completedBookings: { value: 49 }, gmv: { value: 50010 },
    cancellations: { value: 4, byParty: { Customer: 3, Provider: 1 } }, activeBookings: { value: 2 },
  },
  activeByStatus: [{ status: 'InProgress', count: 2 }],
}

describe('dashboard (AD-01)', () => {
  it('shows the queues, figures and active bookings, and links pending verification to the queue', async () => {
    const api = fakeApi({ 'GET /auth/me': { body: staffMe() }, 'GET /admin/dashboard': { body: view } })
    renderApp('/')
    expect(await screen.findByText('Rs. 50,010')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Pending verification/ })).toHaveAttribute('href', '/kyc')
    expect(screen.getByText('Open fraud flags')).toBeInTheDocument()
    expect(screen.getByText('Customer 3 · Provider 1')).toBeInTheDocument()
    expect(screen.getByText('In progress')).toBeInTheDocument()
    expect(api.find('GET', '/admin/dashboard')[0].path).toMatch(/from=\d{4}-\d{2}-\d{2}&to=\d{4}-\d{2}-\d{2}/)
  })

  it('checks a custom range before asking the server', async () => {
    const api = fakeApi({ 'GET /auth/me': { body: staffMe() }, 'GET /admin/dashboard': { body: view } })
    renderApp('/')
    await screen.findByText('Rs. 50,010')
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: 'Custom' }))
    const from = screen.getByLabelText('From')
    await user.clear(from)
    await user.type(from, '2099-01-01')
    expect(await screen.findByRole('alert')).toHaveTextContent('The start date must be on or before the end date.')
    expect(api.find('GET', '/admin/dashboard').some((c) => c.path.includes('from=2099'))).toBe(false)
  })
})
