import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const rule = {
  servicePublicId: 's1', service: 'Tap repair', category: 'Plumbing', bookingMode: 'FixedPrice', priceBasis: 'Fixed',
  minPrice: 400, maxPrice: 900, visitFee: null, inspectionFee: null, feeDisclosureEn: null, feeDisclosureNe: null,
  providersWithRates: 5, inactiveRates: 0, lastChanged: null, etag: '"s1"',
}

describe('pricing and commission (AD-06)', () => {
  it('previews the providers a narrower range affects, then saves with that count, If-Match and a reason', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      'GET /admin/pricing-rules': { body: { items: [rule], feeAmountsNote: null } },
      'POST /admin/pricing-rules/s1/preview': { body: { affectedProviderCount: 1, affectedProviders: [{ providerPublicId: 'p1', displayName: 'Maya G.', rate: 800 }], existingBookingsKeepPrice: true } },
      'PUT /admin/pricing-rules/s1': { body: { servicePublicId: 's1', minPrice: 400, maxPrice: 600, ratesMadeInactive: 1, etag: '"s1b"' } },
    })
    renderApp('/catalog/pricing')
    expect(await screen.findByText('Changes apply to new bookings only. Existing bookings keep their price, fees and commission.')).toBeInTheDocument()
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    const max = screen.getByLabelText('Maximum (Rs.)')
    await user.clear(max)
    await user.type(max, '300')
    await user.click(screen.getByRole('button', { name: 'Check impact' }))
    expect(screen.getByText('The maximum must be at least the minimum.')).toBeInTheDocument()
    await user.clear(max)
    await user.type(max, '600')
    await user.click(screen.getByRole('button', { name: 'Check impact' }))
    const dialog = await screen.findByRole('dialog', { name: /Change the price range/ })
    expect(within(dialog).getByText('Maya G. — Rs. 800')).toBeInTheDocument()
    await user.selectOptions(within(dialog).getByLabelText('Reason'), 'market-rates')
    await user.type(within(dialog).getByLabelText('Details'), 'Market survey for December.')
    await user.click(within(dialog).getByRole('button', { name: 'Save change' }))
    expect(await screen.findByText('Saved — 1 provider rates need updating')).toBeInTheDocument()
    const call = api.find('PUT', '/admin/pricing-rules/s1')[0]
    expect(call.body).toMatchObject({ minPrice: 400, maxPrice: 600, expectedAffectedProviderCount: 1, reason: { code: 'market-rates', text: 'Market survey for December.' } })
    expect(call.headers['If-Match']).toBe('"s1"')
    expect(call.headers['Idempotency-Key']).toBeTruthy()
  })

  it('sets a first commission with If-None-Match and changes an existing one with If-Match', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      'GET /admin/commission-rules': { body: { items: [
        { categoryPublicId: 'c1', category: 'Plumbing', commissionPercent: null, effectiveFromUtc: null, changedBy: null, etag: null },
        { categoryPublicId: 'c2', category: 'Cleaning', commissionPercent: 12, effectiveFromUtc: '2026-12-01T00:00:00Z', changedBy: 'Asha Admin', etag: '"k2"' },
      ] } },
      'POST /admin/commission-rules': { body: { commissionPercent: 10 } },
    })
    renderApp('/catalog/pricing')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('tab', { name: 'Commission' }))
    const rows = await screen.findAllByRole('button', { name: 'Change' })

    for (const [index, percent] of [[0, '10'], [1, '15']] as const) {
      await user.click(rows[index])
      const dialog = await screen.findByRole('dialog')
      const input = within(dialog).getByLabelText('New commission (%)')
      await user.clear(input)
      await user.type(input, percent)
      await user.selectOptions(within(dialog).getByLabelText('Reason'), 'policy')
      await user.type(within(dialog).getByLabelText('Details'), 'Agreed commission level.')
      await user.click(within(dialog).getByRole('button', { name: 'Save commission' }))
      await screen.findByText(new RegExp(`is now ${percent}%`))
    }
    const [first, second] = api.find('POST', '/admin/commission-rules')
    expect(first.body).toMatchObject({ categoryId: 'c1', commissionPercent: 10 })
    expect(first.headers['If-None-Match']).toBe('*')
    expect(first.headers['If-Match']).toBeUndefined()
    expect(second.body).toMatchObject({ categoryId: 'c2', commissionPercent: 15 })
    expect(second.headers['If-Match']).toBe('"k2"')
  })
})
