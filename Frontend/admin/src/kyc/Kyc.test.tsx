import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const item = {
  applicationPublicId: 'a1b2c3d4-0000-0000-0000-000000000001', type: 'Individual', isCompanyAdminIdCheck: false,
  applicantName: 'Ram Bahadur', companyName: null, phoneMasked: '98XX-XXX-171', status: 'Submitted',
  submittedAtUtc: '2026-12-20T04:00:00Z', rereview: false, bookable: false, reviewerName: null, documentCount: 3,
}

function detail(overrides: Record<string, unknown> = {}) {
  return {
    applicationPublicId: item.applicationPublicId, type: 'Individual', status: 'UnderReview', reviewer: { name: 'Asha Admin' },
    applicant: { legalFullName: 'Ram Bahadur', dateOfBirth: '1995-04-12', age: 31, under18: false, addressText: 'Kupondole', phoneMasked: '98XX-XXX-171', phoneVerified: true },
    company: null,
    documents: [{ fileId: 'f1', documentType: 'CitizenshipFront', uploadedAtUtc: '2026-12-20T04:00:00Z', contentType: 'image/jpeg', sizeBytes: 17000 }],
    missingSlots: [], services: [], serviceAreas: [], checks: [], skillBadges: [], rereviewDiff: [],
    history: [{ status: 'Submitted', atUtc: '2026-12-20T04:00:00Z' }],
    allowedActions: ['approve', 'requestChanges', 'reject', 'recordCheck'], etag: '"v1"',
    ...overrides,
  }
}

describe('verification queue (AD-02)', () => {
  it('keeps filters in the address, defaults to waiting applications, and opens a row', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      'GET /admin/kyc-applications': { body: { items: [item], page: 1, pageSize: 20, totalCount: 1 } },
      [`GET /admin/kyc-applications/${item.applicationPublicId}`]: { body: detail() },
    })
    const router = renderApp('/kyc')
    expect(await screen.findByText('Ram Bahadur')).toBeInTheDocument()
    expect(api.find('GET', '/admin/kyc-applications')[0].path).toContain('status=Submitted%2CUnderReview')
    const user = userEvent.setup()
    await user.click(screen.getByRole('tab', { name: 'Companies' }))
    await waitFor(() => expect(router.state.location.search).toBe('?type=Company'))
    await waitFor(() => expect(api.calls.at(-1)!.path).toContain('type=Company'))
    await user.click(screen.getByText('Ram Bahadur'))
    expect(await screen.findByRole('heading', { name: 'Applicant details' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe(`/kyc/${item.applicationPublicId}`)
  })

  it('searches by name in a request body, never in the address', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      'GET /admin/kyc-applications': { body: { items: [], page: 1, pageSize: 20, totalCount: 0 } },
      'POST /admin/kyc-applications/search': { body: { items: [item], page: 1, pageSize: 20, totalCount: 1 } },
    })
    const router = renderApp('/kyc')
    await screen.findByText('No applications waiting')
    const user = userEvent.setup()
    await user.type(screen.getByRole('searchbox', { name: 'Search applications' }), 'R')
    await user.click(screen.getByRole('button', { name: 'Search' }))
    expect(screen.getByText('Type at least 2 characters.')).toBeInTheDocument()
    await user.type(screen.getByRole('searchbox', { name: 'Search applications' }), 'am')
    await user.click(screen.getByRole('button', { name: 'Search' }))
    expect(await screen.findByText('Ram Bahadur')).toBeInTheDocument()
    expect(api.find('POST', '/admin/kyc-applications/search')[0].body).toMatchObject({ q: 'Ram' })
    expect(router.state.location.search).not.toContain('Ram')
  })
})

describe('verification decision (AD-03)', () => {
  it('rejects with a reason, sending If-Match and an Idempotency-Key, and shows the logged notice', async () => {
    let reviewed = false
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      [`GET /admin/kyc-applications/${item.applicationPublicId}`]: () => ({ body: reviewed ? detail({ status: 'Rejected', allowedActions: [] }) : detail() }),
      'GET /staff/reason-lists/kyc-decision': { body: { listCode: 'kyc-decision', items: [{ code: 'document-unclear', labelEn: 'Document unclear' }, { code: 'under-18', labelEn: 'Under 18' }, { code: 'other', labelEn: 'Other' }] } },
      [`POST /admin/kyc-applications/${item.applicationPublicId}/reject`]: () => { reviewed = true; return { body: { status: 'Rejected', reapplyAllowedAfterUtc: '2027-01-23T00:00:00Z' } } },
    })
    renderApp(`/kyc/${item.applicationPublicId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Reject' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('This action is logged with your name, the time and your IP address.')).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Reject application' }))
    expect(within(dialog).getByText('Choose a reason.')).toBeInTheDocument()
    await within(dialog).findByRole('option', { name: 'Under 18' })
    await user.selectOptions(within(dialog).getByLabelText('Reason'), 'under-18')
    await user.type(within(dialog).getByLabelText('Message to the applicant'), 'Documents appear altered.')
    await user.click(within(dialog).getByRole('button', { name: 'Reject application' }))
    expect(await screen.findByText(/Rejected — they can re-apply from/)).toBeInTheDocument()
    const call = api.find('POST', `/admin/kyc-applications/${item.applicationPublicId}/reject`)[0]
    expect(call.body).toEqual({ reason: { code: 'under-18', text: 'Documents appear altered.' } })
    expect(call.headers['If-Match']).toBe('"v1"')
    expect(call.headers['Idempotency-Key']).toMatch(/[0-9a-f-]{36}/)
  })

  it('offers Reload when someone else changed the application', async () => {
    fakeApi({
      'GET /auth/me': { body: staffMe() },
      [`GET /admin/kyc-applications/${item.applicationPublicId}`]: { body: detail() },
      [`POST /admin/kyc-applications/${item.applicationPublicId}/approve`]: { status: 412, body: { code: 'PRECONDITION_FAILED' } },
    })
    renderApp(`/kyc/${item.applicationPublicId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Approve application' }))
    const dialog = await screen.findByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Approve application' }))
    expect(await within(dialog).findByText('This record changed since you opened it. Reload to see the latest version.')).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Reload' })).toBeInTheDocument()
  })

  it('blocks approval for an applicant under 18 and while documents are missing', async () => {
    fakeApi({
      'GET /auth/me': { body: staffMe() },
      [`GET /admin/kyc-applications/${item.applicationPublicId}`]: {
        body: detail({ applicant: { ...detail().applicant, age: 17, under18: true }, missingSlots: ['Selfie'] }),
      },
    })
    renderApp(`/kyc/${item.applicationPublicId}`)
    expect(await screen.findByText('The applicant is under 18. Approval is not allowed.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Approve application' })).toBeDisabled()
    expect(screen.getByText('Missing: Live selfie')).toBeInTheDocument()
  })
})
