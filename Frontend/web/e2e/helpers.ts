import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'
import { randomUUID } from 'node:crypto'
import { request, type APIRequestContext, type APIResponse, type Page } from '@playwright/test'

/** Dev accounts from `seed-dev-data` and earlier checks (Development only, clearly fake numbers). */
export const customerPhone = '+9779800000151'
/** Sample company "Sample Cleaners (sample)": admin and a member who can take jobs. */
export const companyAdminPhone = '+9779800000111'
export const companyMemberPhone = '+9779800000112'
export const sitaPhone = '+9779800000101'
export const workers: Record<string, string> = {
  'Sita S. (sample)': '+9779800000101',
  'Hari T. (sample)': '+9779800000102',
  'Maya G. (sample)': '+9779800000103',
}

const api = 'http://localhost:5080/api/v1'

/** In Development the API writes sign-in codes to a file instead of sending SMS. */
const smsFile = join(tmpdir(), 'WorkerMarketplace', 'dev-sms.txt')

function lineCount() {
  return existsSync(smsFile) ? readFileSync(smsFile, 'utf8').split('\n').length : 0
}

/** Waits for a new code for this number that was written after `fromLine`. */
export async function waitForCode(phone: string, fromLine: number): Promise<string> {
  for (let i = 0; i < 50; i++) {
    const lines = readFileSync(smsFile, 'utf8').split('\n').slice(Math.max(0, fromLine - 1))
    const hit = lines.reverse().find((l) => l.includes(`to ${phone}`) && /code is \d{6}/.test(l))
    if (hit) return /code is (\d{6})/.exec(hit)![1]
    await new Promise((r) => setTimeout(r, 200))
  }
  throw new Error(`No sign-in code for ${phone} in ${smsFile}`)
}

/** Signs in through the web pages, the way a customer does. */
export async function signInOnPage(page: Page, phone: string) {
  await page.goto('/sign-in')
  const before = lineCount()
  await page.getByLabel('Mobile number').fill(phone.replace('+977', ''))
  await page.getByRole('button', { name: 'Send code' }).click()
  await page.getByLabel('6-digit code').waitFor()
  // The page sends the code by itself once all 6 digits are typed.
  await page.getByLabel('6-digit code').fill(await waitForCode(phone, before))
  await page.waitForURL((url) => !url.pathname.startsWith('/sign-in'))
}

/**
 * Signs in through the web pages and switches to provider mode: sample accounts start in customer mode on the
 * website. A person with several provider roles picks one on A-04 ("Continue as …").
 */
export async function signInAsProvider(page: Page, phone: string, roleLabel: string) {
  await signInOnPage(page, phone)
  await page.goto('/account/roles')
  const button = page.getByRole('button', { name: `Continue as ${roleLabel}` })
  const current = page.getByText('Current')
  await button.or(current).first().waitFor()
  if (await button.isVisible()) {
    await button.click()
    await page.waitForURL((url) => url.pathname.startsWith('/work'))
  }
}

/** A signed-in API caller for the sides the browser test is not driving. */
export class ApiUser {
  private readonly http: APIRequestContext
  private token: string

  private constructor(http: APIRequestContext, token: string) {
    this.http = http
    this.token = token
  }

  static async signIn(phone: string, app: 'ProviderApp' | 'CustomerApp' = 'ProviderApp') {
    const http = await request.newContext()
    // Reuse the saved sign-in when it still works; codes are limited per number per hour. Refresh tokens change on
    // every use, so the new one is saved each time.
    const saved = join('e2e', '.auth', `api-${phone.replace('+', '')}.json`)
    if (existsSync(saved)) {
      const { refreshToken } = JSON.parse(readFileSync(saved, 'utf8')) as { refreshToken: string }
      const res = await http.post(`${api}/auth/refresh`, { data: { refreshToken } })
      if (res.ok()) return new ApiUser(http, await keep(res, saved))
    }

    const deviceId = `e2e-${app}-${phone}`
    const before = lineCount()
    const sent = await http.post(`${api}/auth/send-otp`, { data: { purpose: 'Login', phone, deviceId } })
    if (!sent.ok()) throw new Error(`send-otp ${sent.status()}: ${await sent.text()}`)
    const code = await waitForCode(phone, before)
    const res = await http.post(`${api}/auth/verify-otp`, {
      data: { purpose: 'Login', phone, code, app, deviceName: 'E2E check', platform: 'android', deviceId },
    })
    if (!res.ok()) throw new Error(`verify-otp ${res.status()}: ${await res.text()}`)
    return new ApiUser(http, await keep(res, saved))
  }

  /**
   * The customer signed in to the browser page, as an API caller. It refreshes inside the page, so the browser
   * keeps the newest sign-in cookie and no extra code is needed.
   */
  static async fromPage(page: Page) {
    await page.goto('/account')
    await page.getByRole('link', { name: 'My cases' }).waitFor()
    const token = await page.evaluate(async () => {
      const res = await fetch('/api/v1/auth/refresh', { method: 'POST', credentials: 'include' })
      return ((await res.json()) as { accessToken: string }).accessToken
    })
    return new ApiUser(await request.newContext(), token)
  }

  /**
   * Whoever is signed in to this browser page, as an API caller (in the mode the page is in). It refreshes inside
   * the page, so the browser keeps the newest sign-in cookie and no extra code is needed.
   */
  static async fromBrowser(page: Page) {
    await page.goto('/help')
    const token = await page.evaluate(async () => {
      const res = await fetch('/api/v1/auth/refresh', { method: 'POST', credentials: 'include' })
      return ((await res.json()) as { accessToken: string }).accessToken
    })
    return new ApiUser(await request.newContext(), token)
  }

  /** Calls the API; returns status, parsed body and the ETag (for If-Match). */
  async call(method: 'GET' | 'POST' | 'PUT', path: string, data?: unknown, headers: Record<string, string> = {}) {
    const res = await this.http.fetch(`${api}${path}`, {
      method,
      data,
      headers: { Authorization: `Bearer ${this.token}`, 'Idempotency-Key': randomUUID(), ...headers },
    })
    const text = await res.text()
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    const body = (text ? JSON.parse(text) : {}) as Record<string, any>
    return { status: res.status(), body, etag: res.headers()['etag'] }
  }

  /** Switches this caller's session to another role (A-04) and keeps the new access token. */
  async switchRole(role: string) {
    const res = await this.ok('PUT', '/auth/me/active-role', { role })
    this.token = res.accessToken as string
  }

  /** Like call, but fails the test unless the API says yes. */
  async ok(method: 'GET' | 'POST' | 'PUT', path: string, data?: unknown) {
    const r = await this.call(method, path, data)
    if (r.status >= 300) throw new Error(`${method} ${path} → ${r.status}: ${JSON.stringify(r.body)}`)
    return r.body
  }

  async dispose() {
    await this.http.dispose()
  }
}

/** Saves the new refresh token (body for app sign-ins, cookie otherwise) and returns the access token. */
async function keep(res: APIResponse, file: string) {
  const body = (await res.json()) as { accessToken: string; refreshToken?: string | null }
  const cookie = res.headersArray().find((h) => h.name.toLowerCase() === 'set-cookie' && h.value.startsWith('rt='))
  const refreshToken = body.refreshToken ?? cookie?.value.slice(3).split(';')[0]
  if (refreshToken) {
    mkdirSync(dirname(file), { recursive: true })
    writeFileSync(file, JSON.stringify({ refreshToken }))
  }
  return body.accessToken
}

/** Anonymous API caller for permission checks. */
export async function anonymous() {
  return request.newContext({ baseURL: `${api}/` })
}

/**
 * The customer books a fixed-price "Tap repair (sample)" job with the named sample worker at the first time, from
 * tomorrow on, when that worker is free, paid in cash unless said otherwise. Returns the booking id and number.
 */
export async function bookWith(customer: ApiUser, serviceId: string, providerName: string,
  paymentMethod: 'Cash' | 'Online' = 'Cash') {
  const addresses = await customer.ok('GET', '/me/addresses')
  const address = addresses.items[0] as { addressId: string; ward: { wardId: number } }
  const wardId = address.ward.wardId
  for (let d = 1; d <= 14; d++) {
    const date = new Date(Date.now() + d * 86_400_000 + 345 * 60_000).toISOString().slice(0, 10)
    const day = await customer.ok('GET', `/catalog/services/${serviceId}/slots?wardId=${wardId}&date=${date}`)
    for (const slot of (day.slots as { slotStartUtc: string; slotEndUtc: string; hasAvailableProvider: boolean }[])
      .filter((s) => s.hasAvailableProvider)) {
      const found = await customer.ok('GET', `/providers/search?serviceId=${serviceId}&wardId=${wardId}`
        + `&slotStartUtc=${slot.slotStartUtc}&slotEndUtc=${slot.slotEndUtc}&limit=20`)
      const provider = (found.items as { providerId: string; displayName: string }[])
        .find((p) => p.displayName === providerName)
      if (!provider) continue
      const input = { serviceId, providerId: provider.providerId, addressId: address.addressId,
        slotStartUtc: slot.slotStartUtc, slotEndUtc: slot.slotEndUtc }
      const preview = await customer.ok('POST', '/bookings/price-preview', input)
      const booking = await customer.ok('POST', '/bookings', { ...input,
        description: 'E2E check (provider web): the bathroom tap drips.', uploadIds: [], paymentMethod,
        expectedEstimatedTotal: preview.estimatedTotal })
      return { bookingId: booking.publicId as string, bookingNumber: booking.bookingNumber as string }
    }
  }
  throw new Error(`${providerName} has no free time in the next 14 days`)
}
