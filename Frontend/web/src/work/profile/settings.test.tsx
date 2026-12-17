import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'

afterEach(() => vi.unstubAllGlobals())

const worker = (role = 'IndividualWorker') => me({ roles: [{ role: 'Customer' }, { role }], activeRole: role })
const approved = {
  'GET /provider-applications/me': { body: { items: [{ applicationId: 'a0', type: 'Individual', status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } },
}

function profile(overrides: Record<string, unknown> = {}) {
  return {
    providerId: 'p1', type: 'Individual', displayName: 'Sita S.', status: 'Approved', photo: null, bioEn: null, bioNe: null,
    memberSince: '2026-12-01', ratingAverage: null, ratingCount: 0, completedJobCount: 2,
    badges: [{ badgeId: 'b1', badge: 'IdVerified', category: null }], isOnDuty: true,
    bookability: { isBookable: true, reasons: [], outOfRangeServiceCount: 0 }, openApplication: null, ...overrides,
  }
}

function offered(overrides: Record<string, unknown> = {}) {
  return {
    serviceId: 's1', name: 'Tap repair', category: { categoryId: 'c1', name: 'Plumbing', commissionPercent: 10 },
    bookingMode: 'FixedPrice', priceBasis: 'Fixed', unitName: null, minHours: null, minPrice: 400, maxPrice: 900,
    visitFee: null, feeDisclosure: null, rate: 500, rateStatus: 'Active', isActive: true, ...overrides,
  }
}

describe('my profile (P-18)', () => {
  it('says why customers can’t book and links to the fix', async () => {
    fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/profile': { body: profile({ bookability: { isBookable: false, reasons: ['OffDuty', 'NoAreas'], outOfRangeServiceCount: 1 } }), headers: { ETag: '"p1"' } },
    })
    renderApp('/work/profile', { signedIn: true })

    expect(await screen.findByText('Customers can’t book you right now:')).toBeInTheDocument()
    expect(screen.getByText('You are off duty.')).toBeInTheDocument()
    expect(screen.getByText(/1 rate is outside its new allowed range/)).toBeInTheDocument()
    const fixes = screen.getAllByRole('link', { name: 'Fix this' }).map((a) => a.getAttribute('href'))
    expect(fixes).toEqual(['/work', '/work/profile/areas', '/work/profile/services'])
    expect(screen.getByRole('link', { name: 'Profile' })).toHaveAttribute('href', '/work/profile')
    expect(screen.getByText('✓ ID verified')).toBeInTheDocument()
  })

  it('saves the about text with the version it read, and says so after the form reloads', async () => {
    let bio: string | null = null
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/profile': () => ({ body: profile({ bioEn: bio }), headers: { ETag: bio ? '"p2"' : '"p1"' } }),
      'PUT /provider/profile': (call) => { bio = (call.body as { bioEn: string }).bioEn; return { body: profile({ bioEn: bio }), headers: { ETag: '"p2"' } } },
    })
    renderApp('/work/profile', { signedIn: true })
    const user = userEvent.setup()

    await user.type(await screen.findByLabelText('About you (English)'), 'Plumber for 8 years.')
    await user.click(screen.getByRole('button', { name: 'Save changes' }))

    expect(await screen.findByText('Saved.')).toBeInTheDocument()
    const put = api.find('PUT', '/provider/profile')[0]
    expect(put.headers['If-Match']).toBe('"p1"')
    expect(put.body).toEqual({ photoUploadId: null, removePhoto: false, bioEn: 'Plumber for 8 years.', bioNe: null })
    expect(screen.getByLabelText('About you (English)')).toHaveValue('Plumber for 8 years.')
  })

  it('a save that lost to another device says so and reloads', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/profile': { body: profile(), headers: { ETag: '"p1"' } },
      'PUT /provider/profile': { status: 412, body: { code: 'PRECONDITION_FAILED' } },
    })
    renderApp('/work/profile', { signedIn: true })
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('About you (English)'), 'Hello')
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    expect(await screen.findByText(/This was changed on another device/)).toBeInTheDocument()
    await waitFor(() => expect(api.find('GET', '/provider/profile').length).toBeGreaterThan(1))
  })

  it('public view shows what customers see', async () => {
    fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/public-preview': { body: {
        providerId: 'p1', type: 'Individual', displayName: 'Sita S.', photo: null, bio: 'Plumber for 8 years.', memberSince: '2026-12-01',
        isBookable: true, badges: [], ratingAverage: null, ratingCount: 0, isNew: true, completedJobCount: 2,
        services: [{ serviceId: 's1', name: 'Tap repair', categoryName: 'Plumbing', bookingMode: 'FixedPrice', priceBasis: 'Fixed', rate: 500, unitName: null, minHours: null }],
        areas: [{ municipalityId: 1, municipalityName: 'Lalitpur Metro', wardNos: [1, 2] }],
      } },
    })
    renderApp('/work/profile?view=public', { signedIn: true })
    expect(await screen.findByText('This is what customers see. Phone, documents and address are never shown.')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Sita S.' })).toBeInTheDocument()
    expect(screen.getByText('Plumber for 8 years.')).toBeInTheDocument()
    expect(screen.getByText('Lalitpur Metro')).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Public view' })).toHaveAttribute('aria-selected', 'true')
  })

  it('a team member gets their hours and days off only', async () => {
    fakeApi({
      'GET /auth/me': { body: worker('CompanyMember') },
      'GET /provider-applications/me': { body: { items: [], pendingInvitation: null } },
    })
    renderApp('/work/profile', { signedIn: true })
    expect(await screen.findByText(/Your company manages its public profile/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Working hours' })).toHaveAttribute('href', '/work/profile/hours')
    expect(screen.queryByRole('link', { name: 'Services and rates' })).not.toBeInTheDocument()
  })
})

describe('services and rates', () => {
  const catalog = {
    'GET /catalog/categories': { body: { items: [{ categoryId: 'c1', name: 'Plumbing', nameEn: 'Plumbing', description: null, icon: null, sortOrder: 1 }] } },
    'GET /catalog/categories/c1/services': { body: { items: [
      { serviceId: 's1', name: 'Tap repair', description: null, bookingMode: 'FixedPrice', priceBasis: 'Fixed', minPrice: 400, maxPrice: 900, unitName: null, minHours: null },
      { serviceId: 's3', name: 'Pipe fitting', description: null, bookingMode: 'Both', priceBasis: 'PerHour', minPrice: 300, maxPrice: 700, unitName: null, minHours: 2 },
    ] } },
  }

  it('a rate the admin moved out of range must be fixed; new services need a rate; saved with If-Match', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved, ...catalog,
      'GET /provider/services': { body: { experienceYears: 8, items: [
        offered({ rate: 950, rateStatus: 'OutOfRange' }),
        offered({ serviceId: 's2', name: 'Bathroom refit', bookingMode: 'Quotation', priceBasis: null, minPrice: null, maxPrice: null, rate: null }),
      ] }, headers: { ETag: '"s1"' } },
      'PUT /provider/services': { body: { experienceYears: 8, items: [] }, headers: { ETag: '"s2"' } },
    })
    renderApp('/work/profile/services', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByText(/The allowed range changed/)).toBeInTheDocument()
    expect(screen.getAllByText('Platform fee 10%', { exact: false })).toHaveLength(2)
    await user.click(screen.getByRole('button', { name: '+ Add services' }))
    await user.click(await screen.findByLabelText(/Pipe fitting/))
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    expect(await screen.findByText('Must be between Rs. 400 and Rs. 900.')).toBeInTheDocument()
    expect(screen.getByText('This is required.')).toBeInTheDocument()
    expect(api.find('PUT', '/provider/services')).toHaveLength(0)

    const [tap, pipe] = screen.getAllByLabelText('Your rate')
    await user.clear(tap)
    await user.type(tap, '800')
    await user.type(pipe, '450')
    await user.click(screen.getByRole('button', { name: 'Remove Bathroom refit' }))
    await user.click(screen.getByRole('button', { name: 'Save changes' }))

    await waitFor(() => expect(api.find('PUT', '/provider/services')).toHaveLength(1))
    const put = api.find('PUT', '/provider/services')[0]
    expect(put.headers['If-Match']).toBe('"s1"')
    expect(put.body).toEqual({ services: [{ serviceId: 's1', rate: 800 }, { serviceId: 's3', rate: 450 }], experienceYears: 8 })
  })

  it('a service the platform closed is left out when saving', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/services': { body: { experienceYears: 2, items: [offered(), offered({ serviceId: 's9', name: 'Old service', isActive: false })] }, headers: { ETag: '"s1"' } },
      'PUT /provider/services': { body: { experienceYears: 2, items: [offered()] }, headers: { ETag: '"s2"' } },
    })
    renderApp('/work/profile/services', { signedIn: true })
    const user = userEvent.setup()
    expect(await screen.findByText(/closed by the platform/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    await waitFor(() => expect(api.find('PUT', '/provider/services')).toHaveLength(1))
    expect(api.find('PUT', '/provider/services')[0].body).toEqual({ services: [{ serviceId: 's1', rate: 500 }], experienceYears: 2 })
    expect(await screen.findByText('Saved.')).toBeInTheDocument()
  })
})

describe('areas, hours and days off', () => {
  it('areas keep the saved wards and add new ones', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/areas': { body: { items: [{ municipalityId: 120, municipalityName: 'Lalitpur Metro', wards: [{ wardId: 1201, wardNo: 1, isEnabled: true }, { wardId: 1202, wardNo: 2, isEnabled: false }] }] }, headers: { ETag: '"a1"' } },
      'GET /geo/areas?level=Province&enabledOnly=true': { body: { items: [{ id: 3, name: 'Bagmati', nameEn: 'Bagmati' }] } },
      'GET /geo/areas?level=District&parentId=3&enabledOnly=true': { body: { items: [{ id: 25, name: 'Lalitpur', nameEn: 'Lalitpur' }] } },
      'GET /geo/areas?level=Municipality&parentId=25&enabledOnly=true': { body: { items: [{ id: 120, name: 'Lalitpur Metro', nameEn: 'Lalitpur Metro' }] } },
      'GET /geo/areas?level=Ward&parentId=120&enabledOnly=true': { body: { items: [1, 3].map((no) => ({ id: 1200 + no, name: `${no}`, nameEn: `${no}`, wardNo: no })) } },
      'PUT /provider/areas': { body: { items: [] }, headers: { ETag: '"a2"' } },
    })
    renderApp('/work/profile/areas', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByText('2 wards chosen')).toBeInTheDocument()
    expect(screen.getByText(/1 of your wards is closed for now/)).toBeInTheDocument()
    await screen.findByRole('option', { name: 'Lalitpur' })
    await user.selectOptions(screen.getByLabelText('District'), '25')
    await user.selectOptions(await screen.findByLabelText('Municipality'), '120')
    await user.click(await screen.findByLabelText('Ward 3'))
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    await waitFor(() => expect(api.find('PUT', '/provider/areas')).toHaveLength(1))
    expect(api.find('PUT', '/provider/areas')[0]).toMatchObject({ body: { wardIds: [1201, 1202, 1203] }, headers: { 'If-Match': '"a1"' } })
  })

  it('a team member can follow the company’s hours', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker('CompanyMember') },
      'GET /provider-applications/me': { body: { items: [], pendingInvitation: null } },
      'GET /provider/availability?scope=Self': { body: { scope: 'Self', followsCompanyHours: false, weekly: [{ dayOfWeek: 1, ranges: [{ start: '10:00', end: '16:00' }] }] }, headers: { ETag: '"h1"' } },
      'PUT /provider/availability?scope=Self': { body: { scope: 'Self', followsCompanyHours: true, weekly: [] }, headers: { ETag: '"h2"' } },
    })
    renderApp('/work/profile/hours', { signedIn: true })
    const user = userEvent.setup()
    expect(await screen.findByText('Monday')).toBeInTheDocument()
    await user.click(screen.getByLabelText('Use my company’s working hours'))
    expect(screen.queryByText('Monday')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    await waitFor(() => expect(api.find('PUT', '/provider/availability')).toHaveLength(1))
    expect(api.find('PUT', '/provider/availability')[0].body).toEqual({ weekly: null, followCompanyHours: true })
  })

  it('an individual worker’s hours are saved as the provider’s hours', async () => {
    const week = [0, 1, 2, 3, 4, 5, 6].map((d) => ({ dayOfWeek: d, ranges: d === 6 ? [] : [{ start: '08:00', end: '18:00' }] }))
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/availability?scope=Provider': { body: { scope: 'Provider', followsCompanyHours: false, weekly: week }, headers: { ETag: '"h1"' } },
      'PUT /provider/availability?scope=Provider': { body: { scope: 'Provider', followsCompanyHours: false, weekly: week }, headers: { ETag: '"h2"' } },
    })
    renderApp('/work/profile/hours', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByLabelText(/Saturday/))
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    await waitFor(() => expect(api.find('PUT', '/provider/availability')).toHaveLength(1))
    const body = api.find('PUT', '/provider/availability')[0].body as { weekly: { ranges: unknown[] }[]; followCompanyHours: null }
    expect(body.weekly[6].ranges).toEqual([{ start: '09:00', end: '17:00' }])
    expect(body.followCompanyHours).toBeNull()
    expect(screen.queryByLabelText('Use my company’s working hours')).not.toBeInTheDocument()
  })

  it('days off: checks the range, warns about bookings on those days, and removes a day', async () => {
    let items = [{ dayOffId: 'd1', localDate: '2099-03-02', note: 'Festival' }]
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/days-off': () => ({ body: { items } }),
      'POST /provider/days-off': () => ({ status: 201, body: { items: [], overlappingBookingCount: 2 } }),
      'DELETE /provider/days-off/d1': () => { items = []; return { status: 204 } },
    })
    renderApp('/work/profile/days-off', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByText('Festival', { exact: false })).toBeInTheDocument()
    expect(api.find('GET', '/provider/days-off')[0].path).toMatch(/scope=Self&from=\d{4}-\d{2}-\d{2}&to=/)
    await user.type(screen.getByLabelText('From'), '2099-01-01')
    await user.type(screen.getByLabelText('To (optional)'), '2099-02-15')
    await user.click(screen.getByRole('button', { name: 'Add days off' }))
    expect(await screen.findByText('Up to 30 days at a time.')).toBeInTheDocument()

    await user.clear(screen.getByLabelText('To (optional)'))
    await user.type(screen.getByLabelText('To (optional)'), '2099-01-03')
    await user.type(screen.getByLabelText('Note (optional)'), 'Wedding')
    await user.click(screen.getByRole('button', { name: 'Add days off' }))
    expect(await screen.findByText(/You have 2 bookings on these days/)).toBeInTheDocument()
    const post = api.find('POST', '/provider/days-off')[0]
    expect(post.body).toEqual({ scope: 'Self', fromDate: '2099-01-01', toDate: '2099-01-03', note: 'Wedding' })
    expect(post.headers['Idempotency-Key']).toBeTruthy()

    const list = screen.getByRole('heading', { name: 'Coming days off' }).parentElement!
    await user.click(within(list).getByRole('button', { name: /Remove day off/ }))
    expect(await screen.findByText('No days off planned.')).toBeInTheDocument()
    expect(api.find('DELETE', '/provider/days-off/d1')).toHaveLength(1)
  })

  it('a company admin manages the company’s closed days', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker('CompanyAdmin') }, ...approved,
      'GET /provider/days-off': { body: { items: [] } },
    })
    renderApp('/work/profile/days-off', { signedIn: true })
    expect(await screen.findByRole('heading', { name: 'Company closed days' })).toBeInTheDocument()
    await waitFor(() => expect(api.find('GET', '/provider/days-off')).toHaveLength(1))
    expect(api.find('GET', '/provider/days-off')[0].path).toContain('scope=Company')
  })
})
