import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me, tokens } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

afterEach(() => vi.unstubAllGlobals())

type Step = { step: string; state: string }
const individualSteps = (state = 'Missing'): Step[] =>
  ['personal', 'documents', 'services', 'rates', 'areas', 'availability'].map((step) => ({ step, state }))

function application(overrides: Record<string, unknown> = {}) {
  return {
    applicationId: 'a1', type: 'Individual', status: 'Draft', currentStep: null, providerId: 'p1', companyId: null,
    previousApplicationId: null, steps: individualSteps(), submittedAtUtc: null, decision: null, reapplyAllowedFromUtc: null,
    data: { personal: null, documents: [], services: [], experienceYears: null, rates: [], wardIds: [], weekly: [], company: null },
    isReReview: false, history: [], providerAgreementVersion: 'draft-1', ...overrides,
  }
}
const summary = (app: ReturnType<typeof application>) => ({
  applicationId: app.applicationId, type: app.type, status: app.status, currentStep: app.currentStep,
  submittedAtUtc: app.submittedAtUtc, reapplyAllowedFromUtc: app.reapplyAllowedFromUtc,
})
const worker = (overrides: Record<string, unknown> = {}) =>
  me({ roles: [{ role: 'Customer' }, { role: 'IndividualWorker' }], activeRole: 'IndividualWorker', ...overrides })

/** The API for someone in provider mode with application `app`. */
function applicantApi(app: ReturnType<typeof application>, extra: Parameters<typeof fakeApi>[0] = {}) {
  return fakeApi({
    'GET /auth/me': { body: worker() },
    'GET /provider-applications/me': { body: { items: [summary(app)], pendingInvitation: null } },
    'GET /provider-applications/a1': { body: app, headers: { ETag: '"v1"' } },
    ...extra,
  })
}

describe('becoming a provider: start (P-01)', () => {
  it('a customer starts as an individual worker and lands on the first step in provider mode', async () => {
    let active = 'Customer'
    let started = false
    const app = application()
    const api = fakeApi({
      'GET /auth/me': () => ({ body: me({ roles: started ? [{ role: 'Customer' }, { role: 'IndividualWorker' }] : [{ role: 'Customer' }], activeRole: active }) }),
      'GET /provider-applications/me': () => ({ body: { items: started ? [summary(app)] : [], pendingInvitation: null } }),
      'POST /provider-applications': () => { started = true; return { status: 201, body: app, headers: { ETag: '"v1"' } } },
      'PUT /auth/me/active-role': (call) => { active = (call.body as { role: string }).role; return { body: tokens } },
      'GET /provider-applications/a1': { body: app, headers: { ETag: '"v1"' } },
    })
    const router = renderApp('/work-with-us', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByRole('heading', { name: 'Work with us' })).toBeInTheDocument()
    expect(screen.getByLabelText(/I work on my own/)).toBeChecked()
    await user.click(screen.getByRole('button', { name: 'Start application' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/work/apply/personal'))
    expect(api.find('POST', '/provider-applications')[0].body).toEqual({ type: 'Individual' })
    expect(api.find('POST', '/provider-applications')[0].headers['Idempotency-Key']).toBeTruthy()
    expect(api.find('PUT', '/auth/me/active-role')[0].body).toEqual({ role: 'IndividualWorker' })
    expect(await screen.findByRole('heading', { name: 'Personal details' })).toBeInTheDocument()
    expect(screen.getByText('Step 1 of 6')).toBeInTheDocument()
  })

  it('a company representative starts the company path', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /provider-applications/me': { body: { items: [], pendingInvitation: null } },
      'POST /provider-applications': { status: 409, body: { code: 'REAPPLY_NOT_YET_ALLOWED', reapplyAllowedFromUtc: '2027-01-10T04:00:00Z' } },
    })
    renderApp('/work-with-us', { signedIn: true })
    const user = userEvent.setup()

    await user.click(await screen.findByText('I represent a registered company')) // The radio itself is hidden inside the card.
    await user.click(screen.getByRole('button', { name: 'Start application' }))

    expect(await screen.findByText(/You can apply again from/)).toHaveTextContent('Jan')
    expect(api.find('POST', '/provider-applications')[0].body).toEqual({ type: 'Company' })
  })

  it('someone with a draft is offered to continue it', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /provider-applications/me': { body: { items: [summary(application())], pendingInvitation: null } },
    })
    renderApp('/work-with-us', { signedIn: true })
    expect(await screen.findByRole('heading', { name: 'Continue your application' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Continue application' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Start application' })).not.toBeInTheDocument()
  })

  it('the customer account menu links to it', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /me/profile': { body: { userId: 'u1', fullName: 'Sita Sharma', email: null, phone: '+9779841234567', preferredLanguage: 'en' } },
      'GET /auth/sessions': { body: { items: [] } },
    })
    renderApp('/account', { signedIn: true })
    expect(await screen.findByRole('link', { name: 'Work with us' })).toHaveAttribute('href', '/work-with-us')
  })
})

describe('becoming a provider: steps (P-02…P-07)', () => {
  it('personal details: required fields are checked, then saved with If-Match and the next step opens', async () => {
    const app = application({
      data: { ...application().data, personal: {
        legalFullName: 'Ram Thapa', dateOfBirth: '1995-04-12', gender: null, photo: { fileId: 'f-photo' },
        addressText: 'Kupondole', homeWardId: 12, emergencyContactName: '', emergencyContactPhone: '', emergencyContactRelation: null,
      } },
    })
    const api = applicantApi(app, {
      'GET /geo/areas': { body: { items: [] } },
      'PUT /provider-applications/a1/personal': { body: app, headers: { ETag: '"v2"' } },
    })
    const router = renderApp('/work/apply/personal', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByLabelText('Full name as on your ID')).toHaveValue('Ram Thapa')
    expect(screen.getByText('Already uploaded')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Save and continue' }))
    expect(await screen.findAllByText('This is required.')).toHaveLength(2) // Emergency name and phone.
    expect(api.find('PUT', '/provider-applications/a1/personal')).toHaveLength(0)

    const emergency = screen.getByRole('heading', { name: 'Emergency contact' }).parentElement!
    await user.type(within(emergency).getByLabelText('Name'), 'Sita Thapa')
    await user.type(within(emergency).getByLabelText('Mobile number'), '9851-098-765')
    await user.click(screen.getByRole('button', { name: 'Save and continue' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/work/apply/documents'))
    const put = api.find('PUT', '/provider-applications/a1/personal')[0]
    expect(put.headers['If-Match']).toBe('"v1"')
    expect(put.body).toMatchObject({
      legalFullName: 'Ram Thapa', dateOfBirth: '1995-04-12', photoUploadId: 'f-photo', homeWardId: 12,
      emergencyContactName: 'Sita Thapa', emergencyContactPhone: '9851098765', gender: null,
    })
  })

  it('a server field error shows next to the field (age under 18)', async () => {
    const app = application({
      data: { ...application().data, personal: {
        legalFullName: 'Ram Thapa', dateOfBirth: '2012-01-01', gender: 'Male', photo: { fileId: 'f-photo' }, addressText: 'Kupondole',
        homeWardId: 12, emergencyContactName: 'Sita', emergencyContactPhone: '+9779851098765', emergencyContactRelation: null,
      } },
    })
    applicantApi(app, {
      'GET /geo/areas': { body: { items: [] } },
      'PUT /provider-applications/a1/personal': { status: 422, body: { code: 'VALIDATION_FAILED', errors: { dateOfBirth: ['AGE_UNDER_18'] } } },
    })
    renderApp('/work/apply/personal', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Save draft' }))
    expect(await screen.findByText('You must be 18 or older.')).toBeInTheDocument()
    expect(screen.getByText('Please check the highlighted fields.')).toBeInTheDocument()
  })

  it('identity documents: files upload first, consent is needed, and upload ids are saved', async () => {
    const app = application({ steps: [{ step: 'personal', state: 'Complete' }, ...individualSteps().slice(1)] })
    let n = 0
    const api = applicantApi(app, {
      'GET /geo/areas?level=Province&enabledOnly=false': { body: { items: [{ id: 3, name: 'Bagmati', nameEn: 'Bagmati' }] } },
      'GET /geo/areas?level=District&parentId=3&enabledOnly=false': { body: { items: [{ id: 25, name: 'Lalitpur', nameEn: 'Lalitpur' }] } },
      'POST /uploads': () => ({ status: 201, body: { uploadId: `u${++n}`, contentType: 'image/jpeg', sizeBytes: 10 } }),
      'PUT /provider-applications/a1/documents': { body: app, headers: { ETag: '"v2"' } },
    })
    renderApp('/work/apply/documents', { signedIn: true })
    const user = userEvent.setup()
    const photo = (name: string) => new File(['x'], name, { type: 'image/jpeg' })

    await user.upload(await screen.findByLabelText('Front side'), photo('front.jpg'))
    await user.upload(screen.getByLabelText('Back side'), photo('back.jpg'))
    await user.upload(screen.getByLabelText('Selfie'), photo('me.jpg'))
    expect(await screen.findByText('Uploaded: me.jpg')).toBeInTheDocument()
    expect(api.find('POST', '/uploads')[0].body).toMatchObject({ purpose: 'KycDocument' })
    await user.type(screen.getByLabelText('Document number'), '27-01-76-04512')
    await user.selectOptions(screen.getByLabelText('Issued in province'), '3')
    await user.selectOptions(await screen.findByLabelText('Issued in district'), '25')

    await user.click(screen.getByRole('button', { name: 'Save and continue' }))
    expect(await screen.findByText('Please agree so we can check your documents.')).toBeInTheDocument()
    await user.click(screen.getByLabelText(/I agree that the verification team/))
    await user.click(screen.getByRole('button', { name: 'Save and continue' }))

    await waitFor(() => expect(api.find('PUT', '/provider-applications/a1/documents')).toHaveLength(1))
    expect(api.find('PUT', '/provider-applications/a1/documents')[0].body).toEqual({
      idDocumentKind: 'Citizenship', frontUploadId: 'u1', backUploadId: 'u2', selfieUploadId: 'u3',
      documentNumber: '27-01-76-04512', issueDistrictId: 25, consentGiven: true,
    })
  })

  it('rates: the allowed range is checked before saving; quote-only services need none', async () => {
    const app = application({ data: { ...application().data, services: [{ serviceId: 's1', name: 'Tap repair' }, { serviceId: 's2', name: 'Bathroom refit' }] } })
    const service = (id: string, name: string, bookingMode: string) => ({
      serviceId: id, name, description: null, bookingMode, priceBasis: bookingMode === 'Quotation' ? null : 'Fixed',
      minPrice: bookingMode === 'Quotation' ? null : 400, maxPrice: bookingMode === 'Quotation' ? null : 900, unitName: null, minHours: null,
      category: { categoryId: 'c1', name: 'Plumbing' }, whatsIncluded: null, defaultDurationMinutes: 60, maxQuantity: 1,
      visitFee: null, inspectionFee: null, feeDisclosure: null, isActive: true,
    })
    const api = applicantApi(app, {
      'GET /catalog/services/s1': { body: service('s1', 'Tap repair', 'Both') },
      'GET /catalog/services/s2': { body: service('s2', 'Bathroom refit', 'Quotation') },
      'PUT /provider-applications/a1/rates': { body: app, headers: { ETag: '"v2"' } },
    })
    renderApp('/work/apply/rates', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByText('Price set by quote for each job.')).toBeInTheDocument()
    expect(screen.getByText(/Allowed Rs\. 400 – Rs\. 900/)).toBeInTheDocument()
    await user.type(screen.getByLabelText('Your rate'), '950')
    await user.click(screen.getByRole('button', { name: 'Save draft' }))
    expect(await screen.findByText('Must be between Rs. 400 and Rs. 900.')).toBeInTheDocument()
    expect(api.find('PUT', '/provider-applications/a1/rates')).toHaveLength(0)

    await user.clear(screen.getByLabelText('Your rate'))
    await user.type(screen.getByLabelText('Your rate'), '650')
    await user.click(screen.getByRole('button', { name: 'Save draft' }))
    expect(await screen.findByText('Saved. You can come back to it any time.')).toBeInTheDocument()
    expect(api.find('PUT', '/provider-applications/a1/rates')[0].body).toEqual({ rates: [{ serviceId: 's1', rate: 650 }] })
  })

  it('service areas: "All wards here" picks every ward of the municipality', async () => {
    const app = application()
    const api = applicantApi(app, {
      'GET /geo/areas?level=Province&enabledOnly=true': { body: { items: [{ id: 3, name: 'Bagmati', nameEn: 'Bagmati' }] } },
      'GET /geo/areas?level=District&parentId=3&enabledOnly=true': { body: { items: [{ id: 25, name: 'Lalitpur', nameEn: 'Lalitpur' }] } },
      'GET /geo/areas?level=Municipality&parentId=25&enabledOnly=true': { body: { items: [{ id: 120, name: 'Lalitpur Metro', nameEn: 'Lalitpur Metro' }] } },
      'GET /geo/areas?level=Ward&parentId=120&enabledOnly=true': { body: { items: [1, 2, 3].map((no) => ({ id: 1200 + no, name: `${no}`, nameEn: `${no}`, wardNo: no })) } },
      'PUT /provider-applications/a1/areas': { body: app, headers: { ETag: '"v2"' } },
    })
    renderApp('/work/apply/areas', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByText('0 wards chosen')).toBeInTheDocument()
    await screen.findByRole('option', { name: 'Lalitpur' })
    await user.selectOptions(screen.getByLabelText('District'), '25')
    await user.selectOptions(await screen.findByLabelText('Municipality'), '120')
    await user.click(await screen.findByLabelText('All wards here'))
    expect(screen.getByText('3 wards chosen')).toBeInTheDocument()
    await user.click(screen.getByLabelText('Ward 2'))
    await user.click(screen.getByRole('button', { name: 'Save draft' }))
    await waitFor(() => expect(api.find('PUT', '/provider-applications/a1/areas')).toHaveLength(1))
    expect(api.find('PUT', '/provider-applications/a1/areas')[0].body).toEqual({ wardIds: [1201, 1203] })
  })

  it('working hours: starts from a Sunday–Friday week and refuses overlapping times', async () => {
    const app = application()
    const api = applicantApi(app, { 'PUT /provider-applications/a1/availability': { body: app, headers: { ETag: '"v2"' } } })
    const router = renderApp('/work/apply/availability', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByText('Step 6 of 6')).toBeInTheDocument()
    expect(screen.getByLabelText(/Saturday/)).not.toBeChecked()
    await user.click(screen.getAllByRole('button', { name: '+ Add time' })[0]) // Sunday 18:00–20:00 …
    await user.selectOptions(screen.getAllByLabelText('From')[1], '16:00') // … moved to overlap 09:00–17:00.
    await user.click(screen.getByRole('button', { name: 'Save and review' }))
    expect(await screen.findByText('Sunday: times overlap.')).toBeInTheDocument()

    await user.selectOptions(screen.getAllByLabelText('From')[1], '17:00')
    await user.click(screen.getByRole('button', { name: 'Save and review' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/work/apply'))
    const weekly = (api.find('PUT', '/provider-applications/a1/availability')[0].body as { weekly: { dayOfWeek: number; ranges: unknown[] }[] }).weekly
    expect(weekly[0].ranges).toEqual([{ start: '09:00', end: '17:00' }, { start: '17:00', end: '20:00' }])
    expect(weekly[6]).toEqual({ dayOfWeek: 6, ranges: [] })
  })

  it('a step being checked is read-only', async () => {
    applicantApi(application({ status: 'Submitted', steps: individualSteps('Complete') }), { 'GET /geo/areas': { body: { items: [] } } })
    renderApp('/work/apply/personal', { signedIn: true })
    expect(await screen.findByText('Your application is being checked, so it can’t be changed now.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save and continue' })).not.toBeInTheDocument()
    expect(screen.getByLabelText('Full name as on your ID')).toBeDisabled()
  })
})

describe('company sign-up steps (CO-01, CO-02)', () => {
  const companyApp = () => application({
    type: 'Company', steps: ['company', 'company-documents', 'services', 'rates', 'areas', 'availability'].map((step) => ({ step, state: 'Missing' })),
  })

  it('company details: PAN digits only, ward and representative title saved', async () => {
    const app = companyApp()
    const api = fakeApi({
      'GET /auth/me': { body: me({ roles: [{ role: 'Customer' }, { role: 'CompanyAdmin' }], activeRole: 'CompanyAdmin' }) },
      'GET /provider-applications/me': { body: { items: [summary(app)], pendingInvitation: null } },
      'GET /provider-applications/a1': { body: app, headers: { ETag: '"v1"' } },
      'GET /geo/areas?level=Province&enabledOnly=true': { body: { items: [{ id: 3, name: 'Bagmati', nameEn: 'Bagmati' }] } },
      'GET /geo/areas?level=District&parentId=3&enabledOnly=true': { body: { items: [{ id: 25, name: 'Lalitpur', nameEn: 'Lalitpur' }] } },
      'GET /geo/areas?level=Municipality&parentId=25&enabledOnly=true': { body: { items: [{ id: 120, name: 'Lalitpur Metro', nameEn: 'Lalitpur Metro' }] } },
      'GET /geo/areas?level=Ward&parentId=120&enabledOnly=true': { body: { items: [{ id: 1205, name: '5', nameEn: '5', wardNo: 5 }] } },
      'PUT /provider-applications/a1/company': { body: app, headers: { ETag: '"v2"' } },
    })
    const router = renderApp('/work/apply/company', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByRole('heading', { name: 'Company details' })).toBeInTheDocument()
    await user.type(screen.getByLabelText('Legal name (as registered)'), 'Sparkle Cleaning Services Pvt. Ltd.')
    await user.type(screen.getByLabelText('Trade name'), 'Sparkle Cleaners')
    await user.type(screen.getByLabelText('Registration number'), '214587/076/077')
    await user.type(screen.getByLabelText('PAN / VAT number'), '609 876 543')
    await user.selectOptions(await screen.findByLabelText('Ward'), '1205')
    await user.type(screen.getByLabelText('Street, tole or landmark'), 'Pulchowk')
    await user.type(screen.getByLabelText('Office mobile'), '9801234567')
    await user.type(screen.getByLabelText('Your position'), 'Managing Director')
    await user.click(screen.getByRole('button', { name: 'Save and continue' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/work/apply/company-documents'))
    expect(api.find('PUT', '/provider-applications/a1/company')[0].body).toEqual({
      legalName: 'Sparkle Cleaning Services Pvt. Ltd.', tradeName: 'Sparkle Cleaners', registrationNo: '214587/076/077',
      panVatNo: '609876543', officeAddressText: 'Pulchowk', officeWardId: 1205, contactPhone: '9801234567', email: null,
      representativeTitle: 'Managing Director', logoUploadId: null,
    })
  })

  it('business documents accept PDFs', async () => {
    const app = companyApp()
    let n = 0
    const api = fakeApi({
      'GET /auth/me': { body: me({ roles: [{ role: 'CompanyAdmin' }], activeRole: 'CompanyAdmin' }) },
      'GET /provider-applications/me': { body: { items: [summary(app)], pendingInvitation: null } },
      'GET /provider-applications/a1': { body: app, headers: { ETag: '"v1"' } },
      'POST /uploads': () => ({ status: 201, body: { uploadId: `d${++n}`, contentType: 'application/pdf', sizeBytes: 10 } }),
      'PUT /provider-applications/a1/company-documents': { body: app, headers: { ETag: '"v2"' } },
    })
    renderApp('/work/apply/company-documents', { signedIn: true })
    const user = userEvent.setup()
    const pdf = (name: string) => new File(['%PDF'], name, { type: 'application/pdf' })

    await user.upload(await screen.findByLabelText('Company registration certificate'), pdf('reg.pdf'))
    await user.upload(screen.getByLabelText('PAN / VAT certificate'), pdf('pan.pdf'))
    await user.upload(screen.getByLabelText('Authority letter'), pdf('letter.pdf'))
    await user.click(await screen.findByLabelText(/I agree that the verification team/))
    await user.click(screen.getByRole('button', { name: 'Save draft' }))

    await waitFor(() => expect(api.find('PUT', '/provider-applications/a1/company-documents')).toHaveLength(1))
    expect(api.find('PUT', '/provider-applications/a1/company-documents')[0].body).toEqual({
      registrationCertificateUploadId: 'd1', panVatCertificateUploadId: 'd2', authorityLetterUploadId: 'd3', consentGiven: true,
    })
  })
})

describe('review, submit and status (P-08, P-09)', () => {
  it('sending needs every step and the confirmation, and accepts the agreement version from the API', async () => {
    const app = application({ steps: individualSteps('Complete') })
    const sent = application({ status: 'Submitted', steps: individualSteps('Complete'), submittedAtUtc: '2026-12-17T05:00:00Z' })
    let submitted = false
    const api = fakeApi({
      'GET /auth/me': { body: worker() },
      'GET /provider-applications/me': () => ({ body: { items: [summary(submitted ? sent : app)], pendingInvitation: null } }),
      'GET /provider-applications/a1': () => ({ body: submitted ? sent : app, headers: { ETag: '"v1"' } }),
      'POST /provider-applications/a1/submit': () => { submitted = true; return { body: sent } },
    })
    renderApp('/work/apply', { signedIn: true })
    const user = userEvent.setup()

    const send = await screen.findByRole('button', { name: 'Send application' })
    expect(send).toBeDisabled()
    await user.click(screen.getByLabelText(/I confirm the information is true/))
    await user.click(send)
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Send application' }))

    expect(await screen.findByRole('heading', { name: 'We’re checking your application' })).toBeInTheDocument()
    const call = api.find('POST', '/provider-applications/a1/submit')[0]
    expect(call.body).toEqual({ providerAgreementVersion: 'draft-1', confirmInformationTrue: true })
    expect(call.headers['Idempotency-Key']).toBeTruthy()
    expect(screen.getAllByRole('link', { name: /^View / })).toHaveLength(6)
  })

  it('an incomplete application is kept with the steps to finish', async () => {
    applicantApi(application({ steps: individualSteps('Complete') }), {
      'POST /provider-applications/a1/submit': { status: 422, body: { code: 'APPLICATION_INCOMPLETE', errors: { rates: ['MISSING'] } } },
    })
    renderApp('/work/apply', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByLabelText(/I confirm the information is true/))
    await user.click(screen.getByRole('button', { name: 'Send application' }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Send application' }))
    expect(await screen.findByText('Please finish: Rates.')).toBeInTheDocument()
  })

  it('changes asked for: the reason shows and the step is marked', async () => {
    applicantApi(application({
      status: 'ChangesRequested', steps: [{ step: 'personal', state: 'Complete' }, { step: 'documents', state: 'ChangesRequested' }, ...individualSteps('Complete').slice(2)],
      decision: { status: 'ChangesRequested', reason: { code: 'doc-unclear', label: 'ID photo is not clear' }, note: 'Back side is blurred.', reviewedAtUtc: '2026-12-16T05:00:00Z' },
    }))
    renderApp('/work/apply', { signedIn: true })
    expect(await screen.findByText('Our team asked for changes')).toBeInTheDocument()
    expect(screen.getByText('ID photo is not clear')).toBeInTheDocument()
    expect(screen.getByText('Back side is blurred.')).toBeInTheDocument()
    expect(screen.getByText('Needs a change')).toBeInTheDocument()
  })

  it('provider home and jobs before approval point to the application', async () => {
    applicantApi(application({ steps: [{ step: 'personal', state: 'Complete' }, ...individualSteps().slice(1)] }), {
      'GET /provider/jobs': { status: 403, body: { code: 'PROVIDER_NOT_APPROVED' } },
    })
    renderApp('/work', { signedIn: true })
    const user = userEvent.setup()
    expect(await screen.findByText('Finish your application to start getting jobs.')).toBeInTheDocument()
    expect(screen.getByText('1 of 6 steps done')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /duty/ })).not.toBeInTheDocument()

    await user.click(screen.getAllByRole('link', { name: 'Jobs' })[0])
    expect(await screen.findByText('You can get jobs once your application is approved.')).toBeInTheDocument()
  })
})
