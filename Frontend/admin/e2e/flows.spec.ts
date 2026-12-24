import type { Page } from '@playwright/test'
import { test, expect } from './fixtures'
import { ApiUser, customerPhone, jpeg, mayaPhone, nepalToday, sitaPhone } from './helpers'

/**
 * The three staff flows of the Phase 10 exit check (D-114), on fresh data made through the API each run:
 * one KYC approval, one dispute resolution, and one restriction with its audit row.
 */

test('a verification reviewer records the checks and approves a new worker', async ({ page }) => {
  // A new person signs up on the provider app and applies as an individual worker. They offer "House wiring check
  // (sample)" only, which the other checks never search, so the new worker doesn't change them. (An ID change by a
  // sample worker would rename them: approval rebuilds the display name from the legal name.)
  const phone = `+97798${String(10_000_000 + Math.floor(Math.random() * 89_999_999))}`
  const applicant = await ApiUser.signIn(phone)
  const customer = await ApiUser.signIn(customerPhone, 'CustomerApp')
  let applicationId: string
  try {
    const me = await applicant.ok('GET', '/auth/me')
    const profile = await applicant.call('GET', '/me/profile')
    await applicant.ok('PUT', '/me/profile', { fullName: 'Bikash Rai', email: null, preferredLanguage: 'en' }, { 'If-Match': profile.etag! })
    await applicant.ok('POST', '/me/terms-acceptances', {
      acceptances: Object.entries(me.terms.requiredVersions as Record<string, string>)
        .map(([documentType, documentVersion]) => ({ documentType, documentVersion })),
      ageConfirmed18: true,
    })
    const ward = (await customer.ok('GET', '/me/addresses')).items[0].ward as { wardId: number; district: { districtId: number } }
    const found = await customer.ok('GET', `/catalog/search?q=${encodeURIComponent('House wiring')}&limit=10`)
    const service = (found.services as { serviceId: string; name: string; bookingMode: string; minPrice: number | null; maxPrice: number | null }[])
      .find((x) => x.name === 'House wiring check (sample)')!
    const rate = Math.round(((service.minPrice ?? 500) + (service.maxPrice ?? service.minPrice ?? 500)) / 2)

    const started = await applicant.ok('POST', '/provider-applications', { type: 'Individual' })
    applicationId = started.applicationId as string
    const path = `/provider-applications/${applicationId}`
    const step = async (name: string, body: unknown) =>
      applicant.ok('PUT', `${path}/${name}`, body, { 'If-Match': (await applicant.call('GET', path)).etag! })
    const upload = async (label: string, purpose = 'KycDocument') =>
      applicant.upload(await jpeg(page, label), `${label}.jpg`, 'image/jpeg', purpose)
    await step('personal', {
      legalFullName: 'Bikash Kumar Rai', dateOfBirth: '1992-03-14', photoUploadId: await upload('Profile photo (E2E)', 'ProfilePhoto'),
      addressText: 'Koteshwor', homeWardId: ward.wardId, emergencyContactName: 'Gita Rai', emergencyContactPhone: '9851000000',
    })
    await step('documents', {
      idDocumentKind: 'Citizenship', frontUploadId: await upload('Front of ID (E2E)'), backUploadId: await upload('Back of ID (E2E)'),
      selfieUploadId: await upload('Selfie (E2E)'), documentNumber: '27-01-75-0' + phone.slice(-4),
      issueDistrictId: ward.district.districtId, consentGiven: true,
    })
    await step('services', { services: [{ serviceId: service.serviceId }], experienceYears: 4 })
    // A quotation service has no fixed rate.
    await step('rates', { rates: service.bookingMode === 'Quotation' ? [] : [{ serviceId: service.serviceId, rate }] })
    await step('areas', { wardIds: [ward.wardId] })
    await step('availability', { weekly: [{ dayOfWeek: 1, ranges: [{ start: '09:00', end: '17:00' }] }] })
    await applicant.ok('POST', `${path}/submit`, { providerAgreementVersion: 'draft-1', confirmInformationTrue: true })
  } finally {
    await applicant.dispose()
    await customer.dispose()
  }

  await page.goto(`/kyc/${applicationId}`)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  const decision = page.locator('section, div').filter({ has: page.getByRole('heading', { name: 'Decision' }) }).last()
  const startReview = page.getByRole('button', { name: 'Start review' })
  if (await startReview.isVisible()) {
    await startReview.click()
    await expect(startReview).toHaveCount(0)
  }
  // Record every check as passed.
  while (await decision.getByRole('button', { name: 'Yes', exact: true }).count() > 0) {
    const before = await decision.getByRole('button', { name: 'Yes', exact: true }).count()
    await decision.getByRole('button', { name: 'Yes', exact: true }).first().click()
    await expect(decision.getByRole('button', { name: 'Yes', exact: true })).toHaveCount(before - 1)
  }
  await page.getByRole('button', { name: 'Approve application' }).click()
  const dialog = page.getByRole('dialog', { name: 'Approve application' })
  await dialog.getByLabel(/Note/).fill('Documents checked against the selfie (E2E check).')
  await dialog.getByRole('button', { name: 'Approve application' }).click()
  await expect(dialog).toHaveCount(0)
  await expect(page.getByText('Approved').first()).toBeVisible()

  await page.goto(`/audit?action=kyc.approve&targetId=${applicationId}`)
  await expect(page.getByRole('table', { name: 'Audit entries' }).getByText('kyc.approve')).toBeVisible()
})

test('an admin resolves a dispute raised at hand-in and the case shows the outcome', async ({ page }) => {
  // A cash job with Sita: booked, done and handed in; the customer reports a problem instead of confirming.
  const customer = await ApiUser.signIn(customerPhone, 'CustomerApp')
  const sita = await ApiUser.signIn(sitaPhone)
  let caseId: string
  try {
    const job = await bookCashJob(customer, 'Sita S. (sample)')
    const path = `/bookings/${job}`
    await sita.ok('POST', `${path}/accept`, {})
    await sita.ok('POST', `${path}/start-travel`, {})
    const arrival = await customer.ok('GET', `${path}/otp/arrival`)
    await sita.ok('POST', `${path}/verify-arrival`, { code: arrival.code })
    await sita.ok('POST', `${path}/start-work`, {})
    await sita.ok('POST', `${path}/submit-work`, { notes: 'Fixed the tap. (E2E admin dispute check)' })
    const reported = await customer.ok('POST', `${path}/report-problem`, {
      categoryCode: 'work-not-completed', description: 'The tap still drips after the visit (E2E check).', uploadIds: [],
    })
    caseId = reported.case.publicId as string
  } finally {
    await customer.dispose()
    await sita.dispose()
  }

  await page.goto(`/cases/${caseId}`)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await page.getByRole('button', { name: 'Resolve with outcomes' }).click()
  const dialog = page.getByRole('dialog', { name: /^Resolve / })
  await dialog.getByLabel('Rework visit').check()
  const tomorrow = new Date(Date.parse(nepalToday()) + 86_400_000).toISOString().slice(0, 10)
  await dialog.getByLabel('Rework day').fill(tomorrow)
  await dialog.getByLabel('What must be redone').fill('Replace the washer again and test the tap with the customer.')
  await dialog.getByLabel('Warning to the provider').check()
  await dialog.getByLabel('Message to both sides').fill('Sita will come back tomorrow at the same time to finish the job.')
  await dialog.getByRole('button', { name: 'Check the effect' }).click()
  await expect(dialog.getByText('What will happen')).toBeVisible()
  await dialog.getByRole('button', { name: 'Resolve case' }).click()
  await expect(dialog).toHaveCount(0)
  await expect(page.getByText('Resolved').first()).toBeVisible()

  await page.goto(`/audit?action=case.resolve&targetId=${caseId}`)
  await expect(page.getByRole('table', { name: 'Audit entries' }).getByText('case.resolve')).toBeVisible()
})

test('an admin restricts an account, the reason lands in the audit log, then lifts it', async ({ page }) => {
  await page.goto('/people/users')
  await page.getByLabel('Search users').fill(mayaPhone.slice(-4))
  await page.getByLabel('Search users').press('Enter')
  await page.getByRole('row', { name: /Maya G\./ }).first().click()
  await page.waitForURL(/\/people\/users\/[0-9a-f-]{36}$/)
  const userId = page.url().split('/').pop()!
  await liftIfRestricted(page)

  const marker = `E2E-${Date.now()}`
  const reason = `${marker}: repeated late arrivals reported this week.`
  await page.getByRole('button', { name: 'Restrict account' }).click()
  const dialog = page.getByRole('dialog', { name: 'Restrict account' })
  await dialog.getByLabel('Reason').selectOption({ index: 1 })
  await dialog.getByLabel('Details').fill(reason)
  await dialog.getByRole('button', { name: 'Restrict account' }).click()
  await expect(dialog).toHaveCount(0)
  await expect(page.getByText(/^Restricted$/).first()).toBeVisible()

  await page.goto(`/audit?action=user.restrict&targetId=${userId}`)
  const row = page.getByRole('table', { name: 'Audit entries' }).getByRole('row').filter({ hasText: marker })
  await expect(row).toBeVisible()
  await expect(row.getByText('user.restrict')).toBeVisible()

  // Leave the sample worker usable for the other checks.
  await page.goto(`/people/users/${userId}`)
  await liftIfRestricted(page)
})

async function liftIfRestricted(page: Page) {
  const reactivate = page.getByRole('button', { name: 'Reactivate account' })
  await expect(page.getByRole('heading', { name: 'Actions' })).toBeVisible()
  if (!(await reactivate.isVisible())) return
  await reactivate.click()
  const dialog = page.getByRole('dialog', { name: 'Reactivate account' })
  await dialog.getByLabel('Details').fill('Restriction ended after the E2E check.')
  await dialog.getByRole('button', { name: 'Reactivate account' }).click()
  await expect(dialog).toHaveCount(0)
  await expect(reactivate).toHaveCount(0)
}

/** Books "Tap repair (sample)" in cash with the named worker at the first free time from tomorrow; returns the id. */
async function bookCashJob(customer: ApiUser, providerName: string) {
  const found = await customer.ok('GET', `/catalog/search?q=${encodeURIComponent('Tap repair')}&limit=10`)
  const serviceId = (found.services as { serviceId: string; name: string }[]).find((s) => s.name === 'Tap repair (sample)')!.serviceId
  const address = (await customer.ok('GET', '/me/addresses')).items[0] as { addressId: string; ward: { wardId: number } }
  for (let d = 1; d <= 14; d++) {
    const date = new Date(Date.now() + d * 86_400_000 + 345 * 60_000).toISOString().slice(0, 10)
    const day = await customer.ok('GET', `/catalog/services/${serviceId}/slots?wardId=${address.ward.wardId}&date=${date}`)
    for (const slot of (day.slots as { slotStartUtc: string; slotEndUtc: string; hasAvailableProvider: boolean }[])
      .filter((s) => s.hasAvailableProvider)) {
      const providers = await customer.ok('GET', `/providers/search?serviceId=${serviceId}&wardId=${address.ward.wardId}`
        + `&slotStartUtc=${slot.slotStartUtc}&slotEndUtc=${slot.slotEndUtc}&limit=20`)
      const provider = (providers.items as { providerId: string; displayName: string }[]).find((p) => p.displayName === providerName)
      if (!provider) continue
      const input = { serviceId, providerId: provider.providerId, addressId: address.addressId,
        slotStartUtc: slot.slotStartUtc, slotEndUtc: slot.slotEndUtc }
      const preview = await customer.ok('POST', '/bookings/price-preview', input)
      const booking = await customer.ok('POST', '/bookings', { ...input,
        description: 'E2E check (admin dispute): the bathroom tap drips.', uploadIds: [], paymentMethod: 'Cash',
        expectedEstimatedTotal: preview.estimatedTotal })
      return booking.publicId as string
    }
  }
  throw new Error(`${providerName} has no free time in the next 14 days`)
}
