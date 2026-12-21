import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

afterEach(() => vi.unstubAllGlobals())

const worker = me({ roles: [{ role: 'Customer' }, { role: 'IndividualWorker' }], activeRole: 'IndividualWorker' })
const admin = me({ roles: [{ role: 'Customer' }, { role: 'CompanyAdmin' }], activeRole: 'CompanyAdmin' })
const member = me({ roles: [{ role: 'Customer' }, { role: 'CompanyMember' }], activeRole: 'CompanyMember' })
const approved = (type: string) => ({
  'GET /provider-applications/me': { body: { items: [{ applicationId: 'a0', type, status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } },
})

function review(overrides: Record<string, unknown> = {}) {
  return {
    reviewId: 'v1', rating: 4, comment: 'On time and tidy.', customerFirstName: 'Ram',
    service: { publicId: 's1', name: 'Tap repair' }, createdAtUtc: '2026-12-16T03:00:00Z', bookingId: 'b1',
    bookingNumber: 'WM-10001', member: null, isHidden: false, reply: null, allowedActions: ['reply'], ...overrides,
  }
}
function page(overrides: Record<string, unknown> = {}) {
  return {
    scope: 'provider', providerName: 'Sita S.',
    summary: { ratingAverage: 4.5, ratingCount: 4, distribution: { 5: 2, 4: 2, 3: 0, 2: 0, 1: 0 } },
    items: [review()], nextCursor: null, ...overrides,
  }
}

describe('reviews received (P-19)', () => {
  it('shows the summary and reviews, and posts a reply once after a confirm step', async () => {
    let replied = false
    const api = fakeApi({
      'GET /auth/me': { body: worker }, ...approved('Individual'),
      'GET /provider/reviews': () => ({ body: replied
        ? page({ items: [review({ allowedActions: [], reply: { body: 'Thank you, Ram!', createdAtUtc: '2026-12-16T04:00:00Z', isHidden: false, hiddenReasonLabel: null } })] })
        : page() }),
      'POST /provider/reviews/v1/reply': () => {
        replied = true
        return { status: 201, body: { reviewId: 'v1', body: 'Thank you, Ram!', createdAtUtc: '2026-12-16T04:00:00Z' } }
      },
    })
    const user = userEvent.setup()
    renderApp('/work/reviews', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Reviews' })).toBeInTheDocument()
    expect(screen.getByText('4.5')).toBeInTheDocument()
    expect(screen.getByText('4 reviews')).toBeInTheDocument()
    expect(screen.getByLabelText('5 stars: 2')).toBeInTheDocument()
    expect(screen.getByText('On time and tidy.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'WM-10001' })).toHaveAttribute('href', '/work/jobs/b1')

    await user.click(screen.getByRole('button', { name: 'Reply' }))
    expect(screen.getByText(/Your reply is public, can't be changed/)).toBeInTheDocument()
    await user.type(screen.getByLabelText('Your reply'), ' a ')
    await user.click(screen.getByRole('button', { name: 'Post reply' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Write at least 2 characters.')

    await user.clear(screen.getByLabelText('Your reply'))
    await user.type(screen.getByLabelText('Your reply'), '  Thank you, Ram!  ')
    await user.click(screen.getByRole('button', { name: 'Post reply' }))
    const confirm = screen.getByRole('alertdialog')
    expect(confirm).toHaveTextContent("Post this reply? You can't change it afterwards.")
    expect(api.find('POST', '/provider/reviews/v1/reply')).toHaveLength(0)
    await user.click(within(confirm).getByRole('button', { name: 'Post reply' }))

    expect(await screen.findByText('Thank you, Ram!')).toBeInTheDocument()
    expect(screen.getByText('Reply from Sita S.', { exact: false })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Reply' })).not.toBeInTheDocument()
    const [call] = api.find('POST', '/provider/reviews/v1/reply')
    expect(call.body).toEqual({ body: 'Thank you, Ram!' })
    expect(call.headers['Idempotency-Key']).toBeTruthy()
  })

  it('shows "New" below 3 reviews and marks hidden reviews and replies', async () => {
    fakeApi({
      'GET /auth/me': { body: worker }, ...approved('Individual'),
      'GET /provider/reviews': { body: page({
        summary: { ratingAverage: null, ratingCount: 1, distribution: { 5: 1, 4: 0, 3: 0, 2: 0, 1: 0 } },
        items: [
          review({ reviewId: 'v2', bookingId: 'b2', bookingNumber: 'WM-10002', isHidden: true, comment: null, allowedActions: [] }),
          review({ allowedActions: [], reply: { body: 'Thanks', createdAtUtc: '2026-12-16T04:00:00Z', isHidden: true, hiddenReasonLabel: 'Personal details' } }),
        ],
      }) },
    })
    renderApp('/work/reviews', { signedIn: true })

    expect(await screen.findByText('New')).toBeInTheDocument()
    expect(screen.getByText('Your average shows once you have 3 reviews.')).toBeInTheDocument()
    expect(screen.getByText(/This review was hidden by our team/)).toBeInTheDocument()
    expect(screen.getByText(/Your reply was hidden by our team. Reason: Personal details/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Reply' })).not.toBeInTheDocument()
  })

  it('says when there are no reviews yet', async () => {
    fakeApi({
      'GET /auth/me': { body: worker }, ...approved('Individual'),
      'GET /provider/reviews': { body: page({ summary: { ratingAverage: null, ratingCount: 0, distribution: { 5: 0, 4: 0, 3: 0, 2: 0, 1: 0 } }, items: [] }) },
    })
    renderApp('/work/reviews', { signedIn: true })
    expect(await screen.findByText(/No reviews yet/)).toBeInTheDocument()
  })

  it('tells a company admin which member did each job; a reply already sent reloads the list', async () => {
    let calls = 0
    const api = fakeApi({
      'GET /auth/me': { body: admin }, ...approved('Company'),
      'GET /provider/reviews': () => {
        calls += 1
        // Someone else on the team answered meanwhile.
        return { body: page({ scope: 'company', providerName: 'Valley Cleaners', items: [review(calls === 1
          ? { member: { publicId: 'u2', firstName: 'Bikash' } }
          : { member: { publicId: 'u2', firstName: 'Bikash' }, allowedActions: [], reply: { body: 'Thanks from the office', createdAtUtc: '2026-12-16T04:00:00Z', isHidden: false, hiddenReasonLabel: null } })] }) }
      },
      'POST /provider/reviews/v1/reply': { status: 409, body: { code: 'REPLY_EXISTS', message: 'You have already replied to this review.' } },
    })
    const user = userEvent.setup()
    renderApp('/work/reviews', { signedIn: true })

    expect(await screen.findByText('Done by Bikash')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Reply' }))
    await user.type(screen.getByLabelText('Your reply'), 'Thank you!')
    await user.click(screen.getByRole('button', { name: 'Post reply' }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Post reply' }))
    expect(await screen.findByText('Thanks from the office')).toBeInTheDocument()
    expect(api.find('POST', '/provider/reviews/v1/reply')).toHaveLength(1)
    expect(screen.queryByLabelText('Your reply')).not.toBeInTheDocument()
  })
})

describe('reviews of my jobs (P-24)', () => {
  it('shows a member their own reviews, read-only, and who they count for', async () => {
    fakeApi({
      'GET /auth/me': { body: member },
      'GET /provider/reviews': { body: page({
        scope: 'member', providerName: 'Valley Cleaners',
        items: [review({ allowedActions: [], reply: { body: 'Thank you from the team', createdAtUtc: '2026-12-16T04:00:00Z', isHidden: false, hiddenReasonLabel: null } })],
      }) },
    })
    renderApp('/work/reviews', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Reviews of my jobs' })).toBeInTheDocument()
    expect(screen.getByText('Reviews of the jobs you did. These reviews count for Valley Cleaners.')).toBeInTheDocument()
    expect(screen.getByText('Thank you from the team')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Reply' })).not.toBeInTheDocument()
    expect(screen.queryByText(/Done by/)).not.toBeInTheDocument()
  })

  it('links to reviews from the member profile page', async () => {
    fakeApi({ 'GET /auth/me': { body: member } })
    renderApp('/work/profile', { signedIn: true })
    expect(await screen.findByRole('link', { name: 'Reviews of my jobs' })).toHaveAttribute('href', '/work/reviews')
  })
})
