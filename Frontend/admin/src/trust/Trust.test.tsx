import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const flagId = 'f1000000-0000-0000-0000-000000000001'
const reviewId = 'r1000000-0000-0000-0000-000000000001'

describe('fraud flags (AD-12)', () => {
  it('lists open flags first and closes one as dismissed with a reason and the version read', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['fraud.manage'] }) },
      'GET /admin/fraud-flags': { body: { items: [{ flagPublicId: flagId, target: { type: 'User', id: 'u1', label: 'Sita S.' }, source: 'Rule', flagType: 'many-cancellations', severity: 'Medium', status: 'Open', createdAtUtc: '2026-12-23T04:00:00Z' }], page: 1, pageSize: 20, totalCount: 1, openCount: 1 } },
      [`GET /admin/fraud-flags/${flagId}`]: { body: { flagPublicId: flagId, targets: [{ type: 'User', id: 'u1', label: 'Sita S.' }], source: 'Rule', flagType: 'many-cancellations', severity: 'Medium', status: 'Open', createdAtUtc: '2026-12-23T04:00:00Z', targetAccountStatus: 'Active', evidence: [], notes: [], history: [], etag: '"f-v1"' } },
      [`POST /admin/fraud-flags/${flagId}/close`]: { body: { status: 'Dismissed' } },
    })
    renderApp('/trust/flags')
    const user = userEvent.setup()
    await user.click(await screen.findByText('Many cancellations'))
    expect(api.find('GET', '/admin/fraud-flags')[0].path).toContain('status=Open')
    expect(await screen.findByRole('link', { name: 'Sita S.' })).toHaveAttribute('href', '/people/users/u1')
    await user.click(screen.getByRole('button', { name: 'Close flag' }))
    await user.selectOptions(screen.getByLabelText('Outcome'), 'Dismissed')
    await user.type(screen.getByLabelText('What you found'), 'Cancellations were all weather related.')
    await user.click(screen.getAllByRole('button', { name: 'Close flag' }).at(-1)!)
    expect(await screen.findByText('Flag closed')).toBeInTheDocument()
    const call = api.find('POST', `/admin/fraud-flags/${flagId}/close`)[0]
    expect(call.body).toEqual({ outcome: 'Dismissed', reason: { code: null, text: 'Cancellations were all weather related.' } })
    expect(call.headers['If-Match']).toBe('"f-v1"')
  })
})

describe('review moderation (AD-18)', () => {
  it('hides a review with a reason from the review-hide list and shows the new provider rating', async () => {
    const review = { reviewPublicId: reviewId, rating: 1, comment: 'Call me on 98XXXXXXXX instead', createdAtUtc: '2026-12-22T04:00:00Z', status: 'Visible', provider: 'Hari Plumbing', member: null, customer: 'Sita S.', bookingNumber: 'BK-1001', reply: { status: 'None' } }
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['reviews.moderate'] }) },
      'GET /admin/reviews': { body: { items: [review], page: 1, pageSize: 20, totalCount: 1 } },
      [`GET /admin/reviews/${reviewId}`]: { body: { ...review, hiddenReason: null, providerPublicId: 'p1', bookingPublicId: 'b1', reply: null, providerRating: { average: 4.2, count: 10 }, moderationHistory: [], etag: '"r-v1"' } },
      'GET /staff/reason-lists/review-hide': { body: { listCode: 'review-hide', items: [{ code: 'personal-information', labelEn: 'Contains personal information' }] } },
      [`POST /admin/reviews/${reviewId}/hide`]: { body: { status: 'Hidden', providerRating: { average: 4.6, count: 9 } } },
    })
    const router = renderApp('/trust/reviews')
    const user = userEvent.setup()
    await user.click(await screen.findByText('Call me on 98XXXXXXXX instead'))
    expect(router.state.location.search).toBe(`?open=${reviewId}`)
    await user.click(await screen.findByRole('button', { name: 'Hide review' }))
    await user.selectOptions(await screen.findByLabelText('Reason'), 'personal-information')
    await user.type(screen.getByLabelText('Details'), 'Shares a phone number to deal outside the app.')
    await user.click(screen.getAllByRole('button', { name: 'Hide review' }).at(-1)!)
    expect(await screen.findByText('Review hidden · provider now ★ 4.6 from 9')).toBeInTheDocument()
    expect(api.find('POST', `/admin/reviews/${reviewId}/hide`)[0].headers['If-Match']).toBe('"r-v1"')
  })
})
