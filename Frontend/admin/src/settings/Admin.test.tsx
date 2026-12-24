import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const staffId = 'st000000-0000-0000-0000-000000000002'
const permissionList = { items: [
  { code: 'bookings.view', description: 'View bookings', group: 'Bookings', role: 'Admin' },
  { code: 'refunds.approve', description: 'Approve refunds', group: 'Payments', role: 'Admin' },
  { code: 'cases.assigned', description: 'Work on assigned cases', group: 'Support', role: 'SupportAgent' },
  { code: 'bookings.view-limited', description: 'See bookings of assigned cases', group: 'Support', role: 'SupportAgent' },
  { code: 'chat.read-for-assigned-case', description: 'Read chat of assigned cases', group: 'Support', role: 'SupportAgent' },
] }

describe('reports (AD-13)', () => {
  it('shows totals and rows with readable names and asks again with a category filter', async () => {
    const result = { report: 'bookings', from: '2026-12-01', to: '2026-12-24', summary: { created: 12, completedAmount: 15000 }, columns: ['date', 'created', 'completedAmount'], rows: [{ date: '2026-12-23', created: 3, completedAmount: 4500 }], notes: ['Created counts bookings made that day.'] }
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['reports.view'] }) },
      'GET /admin/reports/bookings': { body: result },
      'GET /catalog/categories': { body: { items: [{ categoryId: 'c1', name: 'Plumbing', nameEn: 'Plumbing' }] } },
      'GET /geo/areas': { body: { items: [] } },
    })
    renderApp('/reports')
    const user = userEvent.setup()
    expect((await screen.findAllByText('Completed value')).length).toBe(2)
    expect(screen.getAllByText('Rs. 15,000').length).toBeGreaterThan(0)
    expect(screen.getByText('Created counts bookings made that day.')).toBeInTheDocument()
    await user.selectOptions(await screen.findByLabelText('Category'), 'c1')
    await screen.findAllByText('Completed value')
    expect(api.find('GET', '/admin/reports/bookings').at(-1)!.path).toContain('categoryId=c1')
  })

  it('refuses a range longer than 366 days without asking the server', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['reports.view'] }) },
      'GET /catalog/categories': { body: { items: [] } },
      'GET /geo/areas': { body: { items: [] } },
    })
    renderApp('/reports?from=2025-01-01&to=2026-12-24')
    expect(await screen.findByText('Choose at most 366 days.')).toBeInTheDocument()
    expect(api.find('GET', '/admin/reports/bookings')).toHaveLength(0)
  })
})

describe('system settings (AD-15)', () => {
  it('saves only the changed values of a group with a reason and the group version', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['settings.manage'] }) },
      'GET /admin/settings': { body: { groups: [{ group: 'booking', etag: '"g-v1"', items: [
        { key: 'booking.response-window.same-day-minutes', value: '30', valueType: 'int', unit: 'minutes', min: 5, max: 240, defaultValue: '30', description: 'Same-day response window' },
        { key: 'jobrequest.max-recipients', value: '5', valueType: 'int', unit: 'providers', min: 1, max: 10, defaultValue: '5', description: 'Providers asked per quote request' },
      ] }], readOnly: [{ key: 'support.hours', value: '09:00–18:00 daily' }] } },
      'PUT /admin/settings': { body: { group: 'booking', changed: [] } },
    })
    renderApp('/settings')
    const user = userEvent.setup()
    const field = await screen.findByLabelText('Same-day response window')
    await user.clear(field)
    await user.type(field, '999')
    expect(screen.getByText('Use a whole number from 5 to 240.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeDisabled()
    await user.clear(field)
    await user.type(field, '45')
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    const dialog = screen.getByRole('dialog')
    expect(within(dialog).getByText('45')).toBeInTheDocument()
    await user.type(within(dialog).getByLabelText('Details'), 'Providers asked for more time to reply.')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await screen.findByText('Settings saved')).toBeInTheDocument()
    const call = api.find('PUT', '/admin/settings')[0]
    expect(call.headers['If-Match']).toBe('"g-v1"')
    expect(call.headers['Idempotency-Key']).toBeTruthy()
    expect(call.body).toEqual({ group: 'booking', changes: [{ key: 'booking.response-window.same-day-minutes', value: '45' }], reason: { code: null, text: 'Providers asked for more time to reply.' } })
  })
})

describe('staff (AD-16)', () => {
  it('adds a support agent with exactly the support permissions', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['staff.manage'] }) },
      'GET /admin/permissions': { body: permissionList },
      'POST /admin/staff': { body: { staff: { userPublicId: staffId, name: 'Ram Support', email: 'ram@example.test', role: 'SupportAgent', permissions: [], status: 'Active', isMe: false, permissionHistory: [], openAssignedCases: 0, failedLoginCount: 0, passwordSetupPending: true, etag: '"s-v1"' }, setupLinkSentTo: 'ram@example.test', setupLinkExpiresAtUtc: '2026-12-25T00:00:00Z' } },
      [`GET /admin/staff/${staffId}`]: { body: { userPublicId: staffId, name: 'Ram Support', email: 'ram@example.test', phoneNumber: '+9779800000199', role: 'SupportAgent', permissions: ['cases.assigned'], status: 'Active', isMe: false, permissionHistory: [], openAssignedCases: 0, failedLoginCount: 0, passwordSetupPending: true, etag: '"s-v1"' } },
    })
    renderApp('/staff/new')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Full name'), 'Ram Support')
    await user.type(screen.getByLabelText(/^Email/), 'ram@example.test')
    await user.type(screen.getByLabelText(/^Mobile number/), '9800000199')
    await user.selectOptions(screen.getByLabelText('Role'), 'SupportAgent')
    expect(screen.getByText('Work on assigned cases')).toBeInTheDocument()
    expect(screen.queryByLabelText(/Approve refunds/)).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Add staff member' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Details'), 'New support agent for the pilot.')
    await user.click(within(dialog).getByRole('button', { name: 'Add and send link' }))
    expect(await screen.findByText('Added · set-up link sent to ram@example.test')).toBeInTheDocument()
    const body = api.find('POST', '/admin/staff')[0].body as { role: string; permissions: string[] }
    expect(body.role).toBe('SupportAgent')
    expect(body.permissions.sort()).toEqual(['bookings.view-limited', 'cases.assigned', 'chat.read-for-assigned-case'])
  })

  it("doesn't let staff change their own account", async () => {
    fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['staff.manage'] }) },
      'GET /admin/permissions': { body: permissionList },
      [`GET /admin/staff/${staffId}`]: { body: { userPublicId: staffId, name: 'Asha Admin', email: 'asha@example.test', phoneNumber: '+9779800000190', role: 'Admin', permissions: ['bookings.view'], status: 'Active', isMe: true, permissionHistory: [], openAssignedCases: 0, failedLoginCount: 0, passwordSetupPending: false, etag: '"s-v1"' } },
    })
    renderApp(`/staff/${staffId}`)
    expect(await screen.findByText('This is your own account. Another admin has to change it.')).toBeInTheDocument()
    expect(screen.getByLabelText('Full name')).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Deactivate' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save changes' })).not.toBeInTheDocument()
  })
})

describe('audit log (AD-14)', () => {
  it('lists the last 7 days, searches text by POST and opens an entry with before and after', async () => {
    const entry = { auditId: '501', occurredAtUtc: '2026-12-24T05:00:00Z', actor: { userPublicId: staffId, name: 'Asha Admin', role: 'Admin' }, action: 'settings.change', target: { type: 'SystemSetting', id: 'booking' }, ipAddress: '10.0.0.5', reasonPreview: 'Providers asked for more time' }
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['audit.view'] }) },
      'GET /admin/audit-logs': { body: { items: [entry], page: 1, pageSize: 20, totalCount: 1 } },
      'POST /admin/audit-logs/search': { body: { items: [entry], page: 1, pageSize: 20, totalCount: 1 } },
      'GET /admin/audit-logs/501': { body: { ...entry, reasonText: 'Providers asked for more time to reply.', before: '{"value":"30"}', after: '{"value":"45"}', correlationId: 'corr-1' } },
    })
    renderApp('/audit')
    const user = userEvent.setup()
    expect(await screen.findByText('settings.change')).toBeInTheDocument()
    expect(api.find('GET', '/admin/audit-logs')[0].path).toMatch(/from=\d{4}-\d{2}-\d{2}&to=/)
    await user.type(screen.getByLabelText('Text'), 'more time')
    await user.click(screen.getByRole('button', { name: 'Apply' }))
    await screen.findByText('settings.change')
    expect(api.find('POST', '/admin/audit-logs/search').at(-1)!.body).toMatchObject({ q: 'more time' })
    await user.click(screen.getByText('settings.change'))
    const dialog = await screen.findByRole('dialog')
    expect(await within(dialog).findByText('Providers asked for more time to reply.')).toBeInTheDocument()
    expect(within(dialog).getByText(/"value": "45"/)).toBeInTheDocument()
  })
})
