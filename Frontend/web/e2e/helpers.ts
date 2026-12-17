import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'
import { randomUUID } from 'node:crypto'
import { request, type APIRequestContext, type APIResponse, type Page } from '@playwright/test'

/** Dev accounts from `seed-dev-data` and earlier checks (Development only, clearly fake numbers). */
export const customerPhone = '+9779800000151'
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

/** A signed-in API caller, used for the provider's side (the provider web comes in Phase 6). */
export class ApiUser {
  private readonly http: APIRequestContext
  private readonly token: string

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

  /** Calls the API; returns status and parsed body. */
  async call(method: 'GET' | 'POST', path: string, data?: unknown) {
    const res = await this.http.fetch(`${api}${path}`, {
      method,
      data,
      headers: { Authorization: `Bearer ${this.token}`, 'Idempotency-Key': randomUUID() },
    })
    const text = await res.text()
    return { status: res.status(), body: text ? (JSON.parse(text) as Record<string, unknown>) : {} }
  }

  /** Like call, but fails the test unless the API says yes. */
  async ok(method: 'GET' | 'POST', path: string, data?: unknown) {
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
