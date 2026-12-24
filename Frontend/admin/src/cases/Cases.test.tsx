import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const me = staffMe({ permissions: ['disputes.view', 'disputes.resolve', 'cases.assign', 'bookings.view'] })
const caseId = 'c1000000-0000-0000-0000-000000000001'
const row = (n: number) => ({
  casePublicId: `c100000${n}-0000-0000-0000-000000000001`, caseNumber: `CS-10${n}`, type: 'Dispute', bookingNumber: `BK-10${n}`,
  raisedBy: { role: 'Customer', firstName: 'Sita' }, parties: [], status: 'Open', assignedAgent: null, recommendation: false,
  escalated: false, firstResponseDueAtUtc: '2099-01-01T00:00:00Z', firstRespondedAtUtc: null, resolutionDueAtUtc: '2099-01-02T00:00:00Z',
  overdue: false, paymentsPaused: true,
})
const detail = {
  casePublicId: caseId, caseNumber: 'CS-101', type: 'Dispute', status: 'UnderReview', category: 'poor-quality', description: 'The tap still leaks.',
  bookingNumber: 'BK-101', bookingPublicId: 'b1', bookingStatus: 'Disputed', raisedBy: { role: 'Customer', name: 'Sita S.', atUtc: '2026-12-23T04:00:00Z' },
  assignedAgent: { userPublicId: 'a1', name: 'Ravi Agent' },
  sla: { firstResponseDueAtUtc: '2026-12-23T08:00:00Z', firstRespondedAtUtc: '2026-12-23T05:00:00Z', resolutionDueAtUtc: '2099-01-01T00:00:00Z', overdue: false, slaStatus: 'OnTime' },
  paymentsPaused: true, evidenceFileIds: [], activity: [{ kind: 'PartyMessage', fromRole: 'Customer', author: 'Sita', body: 'Still leaking.', atUtc: '2026-12-23T04:00:00Z' }],
  recommendations: [{ agent: 'Ravi Agent', outcomes: [{ outcome: 'PartialRefund', amount: 300, faultParty: 'Provider', details: null }], note: 'Leak confirmed by photo.', atUtc: '2026-12-23T06:00:00Z' }],
  payment: { moneyPaid: true, amountPaid: 1200, amountDue: 0, method: 'Online', refundable: 1200, allowedMoneyOutcomes: ['PartialRefund', 'FullRefund'] },
  allowedActions: ['addNote', 'requestInfo', 'reject', 'resolve', 'assign', 'readChat'], etag: '"c-v1"',
}

describe('cases (AD-09…AD-11)', () => {
  it('opens on the open tab by urgency and assigns the selected cases to an agent in one request', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me },
      'GET /admin/cases': { body: { items: [row(1), row(2)], page: 1, pageSize: 20, totalCount: 2 } },
      'GET /admin/cases/agents': { body: { items: [{ userPublicId: 'a1', name: 'Ravi Agent', openCases: 3 }] } },
      'POST /admin/cases/assign': { body: { assigned: [row(1).casePublicId, row(2).casePublicId], failed: [] } },
    })
    renderApp('/cases')
    expect(await screen.findByText('CS-101')).toBeInTheDocument()
    expect(api.find('GET', '/admin/cases')[0].path).toContain('tab=open')
    expect(api.find('GET', '/admin/cases')[0].path).toContain('sort=resolutionDueAtUtc%3Aasc')
    const user = userEvent.setup()
    await user.click(screen.getByLabelText('Select CS-101'))
    await user.click(screen.getByLabelText('Select CS-102'))
    await user.click(screen.getByRole('button', { name: 'Assign to an agent' }))
    await user.selectOptions(await screen.findByLabelText('Agent'), 'a1')
    expect(screen.getByRole('option', { name: 'Ravi Agent — 3 open' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Assign' }))
    expect(await screen.findByText('2 assigned')).toBeInTheDocument()
    expect(api.find('POST', '/admin/cases/assign')[0].body).toEqual({ caseIds: [row(1).casePublicId, row(2).casePublicId], agentId: 'a1', note: null })
  })

  it('passes dashboard filters through instead of a tab', async () => {
    const api = fakeApi({ 'GET /auth/me': { body: me }, 'GET /admin/cases': { body: { items: [], page: 1, pageSize: 20, totalCount: 0 } } })
    renderApp('/cases?assignee=none&status=Open')
    await screen.findByText('No cases match these filters.')
    const path = api.find('GET', '/admin/cases')[0].path
    expect(path).toContain('assignee=none')
    expect(path).not.toContain('tab=')
  })

  it('starts from the recommendation, needs the effect check, then resolves with the version read', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me },
      [`GET /admin/cases/${caseId}`]: { body: detail },
      [`POST /admin/cases/${caseId}/resolve/preview`]: { body: { moneyPaid: true, finalBookingStatus: 'Refunded', refunds: [{ amount: 300, route: 'Gateway', faultParty: 'Provider', commissionReversed: true, providerBears: 270, platformBears: 0 }], pauseLifted: true } },
      [`POST /admin/cases/${caseId}/resolve`]: { body: { status: 'Resolved', finalBookingStatus: 'Refunded', refunds: [] } },
    })
    renderApp(`/cases/${caseId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Resolve with outcomes' }))
    expect(screen.getByLabelText('Partial refund')).toBeChecked()
    expect(screen.queryByLabelText('Reduce the price')).not.toBeInTheDocument()
    const resolve = screen.getByRole('button', { name: 'Resolve case' })
    expect(resolve).toBeDisabled()
    await user.type(screen.getByLabelText('Message to both sides'), 'We refund Rs. 300 because the leak is still there.')
    await user.click(screen.getByRole('button', { name: 'Check the effect' }))
    expect(await screen.findByText(/Refund Rs. 300 via Gateway/)).toBeInTheDocument()
    await user.click(resolve)
    expect(await screen.findByText('CS-101 resolved')).toBeInTheDocument()
    const call = api.find('POST', `/admin/cases/${caseId}/resolve`)[0]
    expect(call.body).toMatchObject({ outcomes: [{ outcome: 'PartialRefund', amount: 300, faultParty: 'Provider' }], reasonToParties: 'We refund Rs. 300 because the leak is still there.' })
    expect(call.headers['If-Match']).toBe('"c-v1"')
  })

  it('reads the booking chat only when asked, because each read is logged', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me },
      [`GET /admin/cases/${caseId}`]: { body: detail },
      [`GET /admin/cases/${caseId}/chat`]: { body: { items: [{ messageId: 'm1', senderRole: 'Provider', senderName: 'Hari', body: 'I will come back tomorrow.', sentAtUtc: '2026-12-23T07:00:00Z', reported: false }], nextCursor: null, accessNotice: 'Your access to this chat is logged.' } },
    })
    renderApp(`/cases/${caseId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('tab', { name: 'Booking chat' }))
    expect(api.find('GET', `/admin/cases/${caseId}/chat`)).toHaveLength(0)
    await user.click(screen.getByRole('button', { name: 'Open chat' }))
    expect(await screen.findByText('I will come back tomorrow.')).toBeInTheDocument()
    expect(screen.getByText('Your access to this chat is logged.')).toBeInTheDocument()
    await waitFor(() => expect(api.find('GET', `/admin/cases/${caseId}/chat`)).toHaveLength(1))
  })
})
