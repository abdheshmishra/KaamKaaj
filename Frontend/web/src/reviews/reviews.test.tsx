import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-16T03:00:00Z')) // 08:45 in Kathmandu.
})
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

const sita = { publicId: 'p1', displayName: 'Sita S.', type: 'Individual', photoUrl: null }
const company = { publicId: 'p3', displayName: 'Valley Plumbers', type: 'Company', photoUrl: null }
const booking = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'b1', bookingNumber: 'WM-10001', bookingType: 'FixedPrice', status: 'Completed', allowedActions: ['report-problem', 'review'],
  service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-15T04:15:00Z',
  slotEndUtc: '2026-12-15T05:15:00Z', address: { label: 'Home', text: 'Near the temple, Sample Metro-4', wardId: 11 },
  description: 'The kitchen tap drips.', photos: [], provider: sita, member: null,
  contact: { providerPhone: null, memberPhone: null, companyPhone: null }, paymentMethod: 'Cash',
  priceSummary: { baseAmount: 500, currentTotal: 500, visitFee: null }, responseDueAtUtc: null, assignDueAtUtc: null,
  cancellation: null, completedAtUtc: '2026-12-15T06:00:00Z', reviewDueAtUtc: '2026-12-29T06:00:00Z', reviewed: false,
  ...overrides,
})
const myReview = (overrides: Record<string, unknown> = {}) => ({
  reviewId: 'v1', booking: { publicId: 'b1', bookingNumber: 'WM-10001', slotStartUtc: '2026-12-15T04:15:00Z' },
  provider: sita, service: { publicId: 's1', name: 'Tap repair' }, rating: 4, comment: 'On time and tidy.',
  createdAtUtc: '2026-12-16T03:00:00Z', isHidden: false, reply: null, ...overrides,
})
const timeline = { items: [], nextCursor: null }
const noQuotes = { items: [], pendingCount: 0, currentTotal: 500 }

describe('writing a review (C-21)', () => {
  it('opens from the booking, needs stars, sends once and thanks the customer', async () => {
    let reviewed = false
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': () => ({ body: reviewed
        ? booking({ allowedActions: ['report-problem'], reviewed: true })
        : booking() }),
      'GET /bookings/b1/timeline': { body: timeline },
      'GET /bookings/b1/quotes': { body: noQuotes },
      'POST /bookings/b1/review': () => {
        reviewed = true
        return { status: 201, body: { reviewId: 'v1', bookingId: 'b1', rating: 4, comment: 'On time and tidy.', createdAtUtc: '2026-12-16T03:00:00Z', isHidden: false } }
      },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1', { signedIn: true })

    expect(await screen.findByText('You can review until Tue 29 Dec.')).toBeInTheDocument()
    await user.click(screen.getByRole('link', { name: 'Write a review' }))
    expect(await screen.findByRole('heading', { name: 'Review Sita S.' })).toBeInTheDocument()
    expect(screen.getByText("You can't change a review after you submit it.")).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Submit review' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Choose 1 to 5 stars.')
    expect(api.find('POST', '/bookings/b1/review')).toHaveLength(0)

    await user.click(screen.getByRole('radio', { name: '4 out of 5 stars' }))
    expect(screen.getByText('Good')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Comment (optional)'), '  On time and tidy.  ')
    await user.click(screen.getByRole('button', { name: 'Submit review' }))

    expect(await screen.findByText('Thanks for your review.')).toBeInTheDocument()
    const [call] = api.find('POST', '/bookings/b1/review')
    expect(call.body).toEqual({ rating: 4, comment: 'On time and tidy.' })
    expect(call.headers['Idempotency-Key']).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Write a review' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Your review' })).toHaveAttribute('href', '/bookings/b1/review')
  })

  it('tells company customers who the review counts for and sends no empty comment', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': { body: booking({ provider: company }) },
      'POST /bookings/b1/review': { status: 201, body: {} },
      'GET /bookings/b1/timeline': { body: timeline },
      'GET /bookings/b1/quotes': { body: noQuotes },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/review', { signedIn: true })

    expect(await screen.findByText('Your review counts for Valley Plumbers and is linked to the team member who did the job.')).toBeInTheDocument()
    await user.click(screen.getByRole('radio', { name: '5 out of 5 stars' }))
    await user.click(screen.getByRole('button', { name: 'Submit review' }))
    await waitFor(() => expect(api.find('POST', '/bookings/b1/review')).toHaveLength(1))
    expect(api.find('POST', '/bookings/b1/review')[0].body).toEqual({ rating: 5 })
  })

  it('shows the review as written once it exists, and why not when it is too late', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': { body: booking({ allowedActions: [], reviewed: true }) },
      'GET /me/reviews': { body: { items: [myReview({ isHidden: true, reply: { body: 'Thank you!', createdAtUtc: '2026-12-16T04:00:00Z' } })], nextCursor: null } },
      'GET /bookings/b2': { body: booking({ publicId: 'b2', allowedActions: [], reviewDueAtUtc: '2026-12-10T06:00:00Z' }) },
    })
    renderApp('/bookings/b1/review', { signedIn: true })
    expect(await screen.findByText('You have already reviewed this job.')).toBeInTheDocument()
    expect(await screen.findByText('On time and tidy.')).toBeInTheDocument()
    expect(screen.getByRole('img', { name: '4 out of 5 stars' })).toBeInTheDocument()
    expect(screen.getByText('Not shown publicly')).toBeInTheDocument()
    expect(screen.getByText('Thank you!')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Submit review' })).not.toBeInTheDocument()
  })

  it('explains a closed review period', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b2': { body: booking({ publicId: 'b2', allowedActions: [], reviewDueAtUtc: '2026-12-10T06:00:00Z' }) },
    })
    renderApp('/bookings/b2/review', { signedIn: true })
    expect(await screen.findByText('The review period ended on Thu 10 Dec.')).toBeInTheDocument()
  })

  it('a review refused as a duplicate shows the booking as it is now', async () => {
    let reviewed = false
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': () => ({ body: reviewed ? booking({ allowedActions: [], reviewed: true }) : booking() }),
      'GET /me/reviews': { body: { items: [myReview()], nextCursor: null } },
      'POST /bookings/b1/review': () => {
        reviewed = true
        return { status: 409, body: { code: 'DUPLICATE_REVIEW' } }
      },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/review', { signedIn: true })
    await user.click(await screen.findByRole('radio', { name: '3 out of 5 stars' }))
    await user.click(screen.getByRole('button', { name: 'Submit review' }))
    expect(await screen.findByText('You have already reviewed this job.')).toBeInTheDocument()
  })
})

describe('my reviews (C-30)', () => {
  it('lists jobs waiting for a review and the reviews written', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /me/reviews/pending': { body: { items: [{ bookingId: 'b2', bookingNumber: 'WM-10002', provider: company,
        service: { publicId: 's1', name: 'Tap repair' }, completedAtUtc: '2026-12-15T06:00:00Z', reviewDueAtUtc: '2026-12-29T06:00:00Z' }] } },
      'GET /me/reviews': { body: { items: [myReview({ reply: { body: 'Thank you, Sita!', createdAtUtc: '2026-12-16T04:00:00Z' } })], nextCursor: null } },
    })
    const user = userEvent.setup()
    renderApp('/account', { signedIn: true })
    await user.click(await screen.findByRole('link', { name: 'My reviews' }))

    const waiting = await screen.findByRole('region', { name: 'Waiting for your review' })
    expect(within(waiting).getByText('Review by Tue 29 Dec')).toBeInTheDocument()
    expect(within(waiting).getByRole('link', { name: 'Write a review' })).toHaveAttribute('href', '/bookings/b2/review')
    const yours = screen.getByRole('region', { name: 'Your reviews' })
    expect(await within(yours).findByText('On time and tidy.')).toBeInTheDocument()
    expect(within(yours).getByRole('link', { name: 'Sita S.' })).toHaveAttribute('href', '/providers/p1')
    expect(within(yours).getByRole('link', { name: 'WM-10001' })).toHaveAttribute('href', '/bookings/b1')
    expect(within(yours).getByText('Thank you, Sita!')).toBeInTheDocument()
    expect(within(yours).queryByText('Not shown publicly')).not.toBeInTheDocument()
  })

  it('says when nothing has been written yet', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /me/reviews/pending': { body: { items: [] } },
      'GET /me/reviews': { body: { items: [], nextCursor: null } },
    })
    renderApp('/account/reviews', { signedIn: true })
    expect(await screen.findByText("You haven't written any reviews yet.")).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Waiting for your review' })).not.toBeInTheDocument()
  })
})

describe('reviews on the provider profile (C-07)', () => {
  const profile = {
    providerId: 'p1', type: 'Individual', displayName: 'Sita S.', photo: null, bio: null, memberSince: '2026-11-01',
    isBookable: true, badges: [], ratingAverage: 4.5, ratingCount: 6, isNew: false, completedJobCount: 8, services: [], areas: [],
  }
  const review = (n: number) => ({ rating: 5, comment: `Great job ${n}`, reviewerFirstName: 'Gita', serviceName: 'Tap repair',
    createdAtUtc: '2026-12-10T03:00:00Z', reply: null })

  it('shows the newest five, then loads the rest on request', async () => {
    const api = fakeApi({
      'GET /providers/p1': { body: profile },
      'GET /providers/p1/reviews?limit=5': { body: { summary: { ratingAverage: 4.5, ratingCount: 6 },
        items: [1, 2, 3, 4, 5].map(review).map((r, i) => (i === 0 ? { ...r, rating: 2, reply: { body: 'Sorry, I will come back.', createdAtUtc: '2026-12-11T03:00:00Z' } } : r)),
        nextCursor: 'c1' } },
      'GET /providers/p1/reviews?limit=20&cursor=c1': { body: { summary: { ratingAverage: 4.5, ratingCount: 6 }, items: [review(6)], nextCursor: null } },
    })
    const user = userEvent.setup()
    renderApp('/providers/p1')

    expect(await screen.findByText('Great job 1')).toBeInTheDocument()
    expect(screen.getByText('Sorry, I will come back.')).toBeInTheDocument()
    expect(screen.getByText('Reply from Sita S. · Fri 11 Dec')).toBeInTheDocument()
    expect(screen.getByRole('img', { name: '2 out of 5 stars' })).toBeInTheDocument()
    expect(screen.getAllByText('Gita · Tap repair')).toHaveLength(5)
    await user.click(screen.getByRole('button', { name: 'See all reviews' }))
    expect(await screen.findByText('Great job 6')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'See all reviews' })).not.toBeInTheDocument()
    expect(api.find('GET', '/providers/p1/reviews')).toHaveLength(2)
  })

  it('says when there are no reviews yet', async () => {
    fakeApi({
      'GET /providers/p1': { body: { ...profile, ratingAverage: null, ratingCount: 0, isNew: true } },
      'GET /providers/p1/reviews': { body: { summary: { ratingAverage: null, ratingCount: 0 }, items: [], nextCursor: null } },
    })
    renderApp('/providers/p1')
    expect(await screen.findByText('No reviews yet.')).toBeInTheDocument()
  })
})
