import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'
import { randomUUID } from 'node:crypto'
import { expect, request, type APIRequestContext, type APIResponse, type Page } from '@playwright/test'

/** Dev sample accounts from `seed-dev-data` (Development only, clearly fake numbers). */
export const customerPhone = '+9779800000151'
export const sitaPhone = '+9779800000101'
export const mayaPhone = '+9779800000103'

const api = 'http://localhost:5080/api/v1'

/** In Development the API writes text messages to this file instead of sending them. */
const smsFile = join(tmpdir(), 'WorkerMarketplace', 'dev-sms.txt')

export function smsLineCount() {
  return existsSync(smsFile) ? readFileSync(smsFile, 'utf8').split('\n').length : 0
}

/** Waits for a sign-in code written after `fromLine`, for this number or (no number) for anyone. */
export async function waitForCode(fromLine: number, phone?: string): Promise<string> {
  for (let i = 0; i < 50; i++) {
    const lines = existsSync(smsFile) ? readFileSync(smsFile, 'utf8').split('\n').slice(Math.max(0, fromLine - 1)) : []
    const hit = lines.reverse().find((l) => (!phone || l.includes(`to ${phone}`)) && /code is \d{6}/.test(l))
    if (hit) return /code is (\d{6})/.exec(hit)![1]
    await new Promise((r) => setTimeout(r, 200))
  }
  throw new Error(`No sign-in code${phone ? ` for ${phone}` : ''} in ${smsFile}`)
}

/** A signed-in phone-app caller (customer or provider) for the sides the admin browser is not driving. */
export class ApiUser {
  private constructor(private readonly http: APIRequestContext, private token: string) {}

  static async signIn(phone: string, app: 'ProviderApp' | 'CustomerApp' = 'ProviderApp') {
    const http = await request.newContext()
    // Reuse the saved sign-in when it still works: codes are limited per number per hour.
    const saved = join('e2e', '.auth', `api-${app}-${phone.replace('+', '')}.json`)
    if (existsSync(saved)) {
      const { refreshToken } = JSON.parse(readFileSync(saved, 'utf8')) as { refreshToken: string }
      const res = await http.post(`${api}/auth/refresh`, { data: { refreshToken } })
      if (res.ok()) return new ApiUser(http, await keep(res, saved))
    }
    const deviceId = `e2e-admin-${app}-${phone}`
    const before = smsLineCount()
    const sent = await http.post(`${api}/auth/send-otp`, { data: { purpose: 'Login', phone, deviceId } })
    if (!sent.ok()) throw new Error(`send-otp ${sent.status()}: ${await sent.text()}`)
    const code = await waitForCode(before, phone)
    const res = await http.post(`${api}/auth/verify-otp`, {
      data: { purpose: 'Login', phone, code, app, deviceName: 'E2E check (admin)', platform: 'android', deviceId },
    })
    if (!res.ok()) throw new Error(`verify-otp ${res.status()}: ${await res.text()}`)
    return new ApiUser(http, await keep(res, saved))
  }

  /** Calls the API; returns status, parsed body and the ETag (for If-Match). */
  async call(method: 'GET' | 'POST' | 'PUT', path: string, data?: unknown, headers: Record<string, string> = {}) {
    const res = await this.http.fetch(`${api}${path}`, {
      method, data, headers: { Authorization: `Bearer ${this.token}`, 'Idempotency-Key': randomUUID(), ...headers },
    })
    const text = await res.text()
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    const body = (text ? JSON.parse(text) : {}) as Record<string, any>
    return { status: res.status(), body, etag: res.headers()['etag'] }
  }

  /** Like call, but fails the test unless the API says yes. */
  async ok(method: 'GET' | 'POST' | 'PUT', path: string, data?: unknown, headers: Record<string, string> = {}) {
    const r = await this.call(method, path, data, headers)
    if (r.status >= 300) throw new Error(`${method} ${path} → ${r.status}: ${JSON.stringify(r.body)}`)
    return r.body
  }

  /** Uploads a file (multipart) and returns its upload id. */
  async upload(bytes: Buffer, name: string, mimeType: string, purpose: string) {
    const res = await this.http.post(`${api}/uploads`, {
      headers: { Authorization: `Bearer ${this.token}`, 'Idempotency-Key': randomUUID() },
      multipart: { file: { name, mimeType, buffer: bytes }, purpose },
    })
    if (!res.ok()) throw new Error(`upload ${res.status()}: ${await res.text()}`)
    return ((await res.json()) as { uploadId: string }).uploadId
  }

  async dispose() {
    await this.http.dispose()
  }
}

async function keep(res: APIResponse, file: string) {
  const body = (await res.json()) as { accessToken: string; refreshToken?: string | null }
  if (body.refreshToken) {
    mkdirSync(dirname(file), { recursive: true })
    writeFileSync(file, JSON.stringify({ refreshToken: body.refreshToken }))
  }
  return body.accessToken
}

/** A small real JPEG made by the browser (documents must be real images). */
export async function jpeg(page: Page, label: string): Promise<Buffer> {
  const data = await page.evaluate((text) => {
    const canvas = document.createElement('canvas')
    canvas.width = 640
    canvas.height = 420
    const g = canvas.getContext('2d')!
    g.fillStyle = '#e8eef7'
    g.fillRect(0, 0, 640, 420)
    g.fillStyle = '#1d3557'
    g.font = '32px sans-serif'
    g.fillText(text, 40, 210)
    return canvas.toDataURL('image/jpeg', 0.9).split(',')[1]
  }, label)
  return Buffer.from(data, 'base64')
}

/** Fails on any console error or page crash seen while the callback runs. */
export async function withoutConsoleErrors(page: Page, run: () => Promise<void>) {
  const errors: string[] = []
  const onConsole = (m: { type(): string; text(): string }) => { if (m.type() === 'error') errors.push(m.text()) }
  const onCrash = (e: Error) => errors.push(e.message)
  page.on('console', onConsole)
  page.on('pageerror', onCrash)
  try {
    await run()
  } finally {
    page.off('console', onConsole)
    page.off('pageerror', onCrash)
  }
  expect(errors, 'console errors').toEqual([])
}

/** Today in Nepal as yyyy-mm-dd. */
export function nepalToday() {
  return new Date(Date.now() + 345 * 60_000).toISOString().slice(0, 10)
}
