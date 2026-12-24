import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const agent = staffMe({ fullName: 'Ravi Agent', activeRole: 'SupportAgent', roles: [{ role: 'SupportAgent' }], permissions: ['cases.assigned', 'chat.read-for-assigned-case'] })
const caseId = 'c2000000-0000-0000-0000-000000000001'
const item = { casePublicId: caseId, caseNumber: 'CS-201', type: 'Complaint', bookingNumber: 'BK-2001', raisedBy: { role: 'Customer', firstName: 'Sita' }, status: 'Open', firstResponseDueAtUtc: '2099-01-01T00:00:00Z', resolutionDueAtUtc: '2099-01-02T00:00:00Z', slaStatus: 'OnTime', lastUpdateAtUtc: '2026-12-24T04:00:00Z' }
const detail = {
  casePublicId: caseId, caseNumber: 'CS-201', type: 'Complaint', status: 'UnderReview', category: 'no-show', description: 'Worker never came.',
  evidenceFileIds: [], sla: { firstResponseDueAtUtc: '2099-01-01T00:00:00Z', resolutionDueAtUtc: '2099-01-02T00:00:00Z', overdue: false, slaStatus: 'OnTime' },
  paymentsPaused: false, booking: { service: 'Tap repair', status: 'Cancelled', slotStartUtc: '2026-12-23T04:00:00Z', area: 'Ward 3', customer: 'Sita', provider: { displayName: 'Hari Plumbing', type: 'Individual' }, timeline: [], quotes: [], payment: null },
  activity: [], chatAvailable: false, escalatedAtUtc: null, allowedActions: ['addNote', 'requestInfo', 'recommend', 'escalate'],
}

describe('support agent screens (SP-01, SP-02)', () => {
  it('takes a support agent to their own cases, with only their menu', async () => {
    const api = fakeApi({ 'GET /auth/me': { body: agent }, 'GET /support/cases': { body: { items: [item], page: 1, pageSize: 20, totalCount: 1 } } })
    const router = renderApp('/')
    expect(await screen.findByText('CS-201')).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/support/cases')
    expect(api.find('GET', '/support/cases')[0].path).toContain('tab=needs-response')
    const menu = screen.getByRole('complementary', { name: 'Main menu' })
    expect(within(menu).getAllByRole('link').map((l) => l.textContent)).toEqual(['✉My cases'])
  })

  it('recommends outcomes with reasoning (an admin decides)', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: agent },
      [`GET /support/cases/${caseId}`]: { body: detail },
      [`POST /support/cases/${caseId}/recommend`]: { body: { status: 'UnderReview' } },
    })
    renderApp(`/support/cases/${caseId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Recommend an outcome' }))
    await user.click(screen.getByRole('button', { name: 'Send recommendation' }))
    expect(screen.getByText('Choose at least one outcome.')).toBeInTheDocument()
    await user.click(screen.getByLabelText('Warning to the provider'))
    await user.type(screen.getByLabelText('Why'), 'The worker did not come and did not call.')
    await user.click(screen.getByRole('button', { name: 'Send recommendation' }))
    expect(await screen.findByText('Recommendation sent to the admins')).toBeInTheDocument()
    expect(api.find('POST', `/support/cases/${caseId}/recommend`)[0].body).toEqual({
      outcomes: [{ outcome: 'ProviderPenalty', amount: null, faultParty: null, details: null }], reasoning: 'The worker did not come and did not call.',
    })
  })

  it('escalates with a reason from the support-escalation list', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: agent },
      [`GET /support/cases/${caseId}`]: { body: detail },
      'GET /staff/reason-lists/support-escalation': { body: { listCode: 'support-escalation', items: [{ code: 'needs-refund-decision', labelEn: 'Needs a refund decision' }] } },
      [`POST /support/cases/${caseId}/escalate`]: { body: { status: 'UnderReview' } },
    })
    renderApp(`/support/cases/${caseId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Escalate to an admin' }))
    await user.selectOptions(await screen.findByLabelText('Reason'), 'needs-refund-decision')
    await user.type(screen.getByLabelText('Details'), 'Customer paid online and wants money back.')
    await user.click(screen.getByRole('button', { name: 'Escalate' }))
    expect(await screen.findByText('Case escalated')).toBeInTheDocument()
    expect(api.find('POST', `/support/cases/${caseId}/escalate`)[0].body).toEqual({ reason: { code: 'needs-refund-decision', text: 'Customer paid online and wants money back.' } })
  })
})
