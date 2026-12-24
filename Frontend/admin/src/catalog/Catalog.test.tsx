import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const category = (id: string, nameEn: string, extra: Record<string, unknown> = {}) => ({
  categoryPublicId: id, nameEn, nameNe: null, descriptionEn: null, descriptionNe: null, iconFileId: null, sortOrder: 1,
  isActive: false, servicesActive: 0, servicesTotal: 0, commissionPercent: null, etag: `"${id}"`, warnings: [], ...extra,
})

describe('categories (AD-04)', () => {
  it('cannot activate without a Nepali name, and saves a new order with the list version', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      'GET /admin/catalog/categories': {
        body: { items: [category('c1', 'Plumbing'), category('c2', 'Cleaning', { nameNe: 'सरसफाइ', isActive: true })] },
        headers: { ETag: '"list-1"' },
      },
      'PUT /admin/catalog/categories/order': { body: { items: [] } },
    })
    renderApp('/catalog/categories')
    const plumbing = (await screen.findByText('Plumbing')).closest('tr')!
    expect(within(plumbing).getByRole('button', { name: 'Activate' })).toBeDisabled()
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: 'Move Cleaning up' }))
    await user.click(screen.getByRole('button', { name: 'Save order' }))
    expect(await screen.findByText('Order saved')).toBeInTheDocument()
    const call = api.find('PUT', '/admin/catalog/categories/order')[0]
    expect(call.body).toEqual({ orderedIds: ['c2', 'c1'] })
    expect(call.headers['If-Match']).toBe('"list-1"')
  })

  it('deactivates with a reason and reports the bookings that continue', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      'GET /admin/catalog/categories': { body: { items: [category('c2', 'Cleaning', { nameNe: 'सरसफाइ', isActive: true })] } },
      'POST /admin/catalog/categories/c2/deactivate': { body: { isActive: false, activeBookingsContinuing: 4 } },
    })
    renderApp('/catalog/categories')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Deactivate' }))
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Details'), 'Pausing while we recheck providers.')
    await user.click(within(dialog).getByRole('button', { name: 'Deactivate category' }))
    expect(await screen.findByText('Category deactivated — 4 existing bookings continue')).toBeInTheDocument()
    const call = api.find('POST', '/admin/catalog/categories/c2/deactivate')[0]
    expect(call.body).toEqual({ reason: { code: null, text: 'Pausing while we recheck providers.' } })
    expect(call.headers['If-Match']).toBe('"c2"')
  })

  it('checks a new category before sending it', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      'GET /admin/catalog/categories': { body: { items: [] } },
      'POST /admin/catalog/categories': { body: category('c9', 'Gardening') },
    })
    renderApp('/catalog/categories')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: '+ Add category' }))
    const dialog = await screen.findByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(within(dialog).getByText('Use 2–60 characters.')).toBeInTheDocument()
    await user.type(within(dialog).getByLabelText('Name (English)'), 'Gardening')
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await screen.findByText('Category saved')).toBeInTheDocument()
    expect(api.find('POST', '/admin/catalog/categories')[0].body).toMatchObject({ nameEn: 'Gardening', nameNe: null })
  })
})

describe('services (AD-05)', () => {
  it('asks for the unit name of a per-unit service before saving', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe() },
      'GET /admin/catalog/categories': { body: { items: [category('c1', 'Plumbing')] } },
      'POST /admin/catalog/services': { body: { servicePublicId: 's9', nameEn: 'Tap fitting', isActive: false, activationBlockedBy: [] } },
      'GET /admin/catalog/services/s9': { body: { servicePublicId: 's9', categoryPublicId: 'c1', nameEn: 'Tap fitting', bookingMode: 'FixedPrice', priceBasis: 'PerUnit', unitNameEn: 'tap', isActive: false, activationBlockedBy: [], etag: '"s9"' } },
    })
    renderApp('/catalog/services/new?categoryId=c1')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Name (English)'), 'Tap fitting')
    await user.click(screen.getByRole('radio', { name: 'Per unit' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(screen.getByText('Name the unit (for example "tap").')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Unit name (English)'), 'tap')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByText('Service added — it starts inactive')).toBeInTheDocument()
    expect(api.find('POST', '/admin/catalog/services')[0].body).toMatchObject({
      categoryId: 'c1', nameEn: 'Tap fitting', bookingMode: 'FixedPrice', priceBasis: 'PerUnit', unitNameEn: 'tap', minHours: null,
    })
  })
})
