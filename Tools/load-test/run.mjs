// Load test at pilot size (step 11.4, NFR-PERF-001, D-127). Plain Node 22, no packages.
//
// Many customers use the API at once. Each signs in with a phone code, adds an address, then keeps looking for
// services, opening worker profiles and their own bookings, and now and then asks for a booking. The script
// measures each kind of request and checks the targets: 95% of reads under 500 ms and writes under 1 s.
//
// Never against a real server: it needs the development sign-in codes (the dev SMS file) and the sample data.
// How to run: Tools/load-test/README.md.
import { readFileSync, writeFileSync, existsSync } from 'node:fs'
import { randomUUID } from 'node:crypto'

const env = (name, fallback) => process.env[name] ?? fallback
const API = env('LOAD_API', 'http://localhost:5080') + '/api/v1'
const USERS = Number(env('LOAD_USERS', '200'))
const RAMP_SECONDS = Number(env('LOAD_RAMP_SECONDS', '60'))
const STEADY_SECONDS = Number(env('LOAD_STEADY_SECONDS', '300'))
const THINK_MS = [Number(env('LOAD_THINK_MIN_MS', '1000')), Number(env('LOAD_THINK_MAX_MS', '4000'))]
const BOOKINGS_PER_USER = Number(env('LOAD_BOOKINGS_PER_USER', '6')) // the server allows 10 an hour
const SMS_FILE = env('LOAD_SMS_FILE', null)
const PHONE_START = Number(env('LOAD_PHONE_START', '9779820000001'))
const OUT = env('LOAD_OUT', 'load-result.json')
const MUNICIPALITY = Number(env('LOAD_MUNICIPALITY', '80001')) // the sample metro
if (!SMS_FILE) throw new Error('Set LOAD_SMS_FILE to the dev SMS file the API writes (Sms__DevFilePath).')

// ---------- measuring ----------
const samples = new Map() // name -> { kind, times: [], statuses: {} }
let phase = 'setup'
function record(name, kind, ms, status) {
  const key = `${phase}:${name}`
  if (!samples.has(key)) samples.set(key, { phase, name, kind, times: [], statuses: {} })
  const s = samples.get(key)
  s.times.push(ms)
  s.statuses[status] = (s.statuses[status] ?? 0) + 1
}

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms))
const pick = (items) => items[Math.floor(Math.random() * items.length)]
const think = () => sleep(THINK_MS[0] + Math.random() * (THINK_MS[1] - THINK_MS[0]))

/** One HTTP call, timed. Returns { status, body, etag }; never throws for HTTP errors. */
async function call(user, name, kind, method, path, { body, key, ifMatch, auth = true } = {}) {
  const headers = { Accept: 'application/json', 'X-Forwarded-For': user.ip }
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (auth && user.token) headers.Authorization = `Bearer ${user.token}`
  if (key) headers['Idempotency-Key'] = key
  if (ifMatch) headers['If-Match'] = ifMatch
  const started = performance.now()
  let status = 'network-error'
  let parsed = null
  let etag = null
  try {
    const response = await fetch(API + path, {
      method, headers, body: body === undefined ? undefined : JSON.stringify(body),
      signal: AbortSignal.timeout(30_000),
    })
    status = response.status
    etag = response.headers.get('etag')
    const text = await response.text()
    parsed = text ? JSON.parse(text) : null
  } catch (error) {
    status = error.name === 'TimeoutError' ? 'timeout' : 'network-error'
  }
  record(name, kind, performance.now() - started, status)
  return { status, body: parsed, etag }
}

// ---------- the shared picture: services and wards ----------
const world = { services: [], wards: [] }
async function loadWorld() {
  const guest = { ip: '10.250.0.1' }
  const categories = await call(guest, 'catalog categories', 'read', 'GET', '/catalog/categories', { auth: false })
  for (const category of categories.body?.items ?? []) {
    const services = await call(guest, 'catalog services', 'read', 'GET',
      `/catalog/categories/${category.categoryId}/services`, { auth: false })
    for (const service of services.body?.items ?? []) {
      if (service.bookingMode !== 'Quotation' && service.priceBasis) world.services.push(service)
    }
  }
  const wards = await call(guest, 'wards', 'read', 'GET', `/geo/areas?level=Ward&parentId=${MUNICIPALITY}&enabledOnly=true`,
    { auth: false })
  world.wards = (wards.body?.items ?? []).map((w) => w.id)
  if (world.services.length === 0 || world.wards.length === 0) {
    throw new Error('No bookable sample services or wards: run seed-dev-data --load-workers 300 on this database.')
  }
}

// ---------- signing in with the dev SMS file ----------
function latestCode(phone, after) {
  if (!existsSync(SMS_FILE)) return null
  const lines = readFileSync(SMS_FILE, 'utf8').split('\n')
  for (let i = lines.length - 1; i >= 0; i--) {
    const line = lines[i]
    if (!line.includes(`to ${phone}:`)) continue
    const at = Date.parse(line.slice(0, 20).replace(' ', 'T'))
    const code = /code is (\d{6})/.exec(line)
    if (code && at >= after - 2000) return code[1]
    if (code) return null
  }
  return null
}

async function signIn(user) {
  const sentAt = Date.now()
  const sent = await call(user, 'auth send-otp', 'write', 'POST', '/auth/send-otp',
    { auth: false, body: { purpose: 'Login', phone: user.phone, deviceId: user.deviceId } })
  if (sent.status !== 200 && sent.status !== 202) throw new Error(`send-otp ${sent.status} ${JSON.stringify(sent.body)}`)
  let code = null
  for (let tries = 0; tries < 50 && !code; tries++) {
    await sleep(200)
    code = latestCode(user.phone, sentAt)
  }
  if (!code) throw new Error(`no code for ${user.phone}`)
  const verified = await call(user, 'auth verify-otp', 'write', 'POST', '/auth/verify-otp', {
    auth: false,
    body: { purpose: 'Login', phone: user.phone, code, app: 'CustomerWeb', deviceName: 'Load test', platform: 'web',
      deviceId: user.deviceId },
  })
  if (verified.status !== 200) throw new Error(`verify-otp ${verified.status} ${JSON.stringify(verified.body)}`)
  user.token = verified.body.accessToken

  const profile = await call(user, 'my profile', 'read', 'GET', '/me/profile')
  if (profile.status === 200 && !profile.body?.fullName) {
    await call(user, 'update profile', 'write', 'PUT', '/me/profile', {
      ifMatch: profile.etag,
      body: { fullName: `Load customer ${user.n}`, email: null, preferredLanguage: profile.body.preferredLanguage ?? 'en' },
    })
  }
  const me = await call(user, 'auth me', 'read', 'GET', '/auth/me')
  if (me.body?.terms?.acceptanceRequired) {
    await call(user, 'accept terms', 'write', 'POST', '/me/terms-acceptances', {
      key: randomUUID(),
      body: {
        acceptances: Object.entries(me.body.terms.requiredVersions)
          .map(([documentType, documentVersion]) => ({ documentType, documentVersion })),
        ageConfirmed18: true,
      },
    })
  }
  const addresses = await call(user, 'my addresses', 'read', 'GET', '/me/addresses')
  let address = addresses.body?.items?.[0]
  if (!address) {
    const added = await call(user, 'add address', 'write', 'POST', '/me/addresses', {
      key: randomUUID(),
      body: { label: 'Home', wardId: pick(world.wards), streetLandmark: `Load street ${user.n}`, latitude: null,
        longitude: null, isDefault: true },
    })
    if (added.status !== 201 && added.status !== 200) throw new Error(`address ${added.status} ${JSON.stringify(added.body)}`)
    address = added.body
  }
  user.addressId = address.addressId
  user.wardId = address.ward?.wardId ?? address.wardId
}

// ---------- what a customer does ----------
function nextDays() {
  const day = new Date(Date.now() + (1 + Math.floor(Math.random() * 6)) * 86_400_000)
  return day.toISOString().slice(0, 10)
}

/** Look for a service: free times on a day, then the workers free at one of them. */
async function search(user) {
  const service = pick(world.services)
  const quantity = service.priceBasis === 'PerHour' ? Math.max(service.minHours ?? 1, 2) : undefined
  const slots = await call(user, 'service slots', 'read', 'GET',
    `/catalog/services/${service.serviceId}/slots?wardId=${user.wardId}&date=${nextDays()}`
      + (quantity ? `&quantity=${quantity}` : ''), { auth: false })
  const free = (slots.body?.slots ?? []).filter((s) => s.hasAvailableProvider)
  if (free.length === 0) return null
  const slot = pick(free)
  const q = new URLSearchParams({ serviceId: service.serviceId, wardId: String(user.wardId),
    slotStartUtc: slot.slotStartUtc, slotEndUtc: slot.slotEndUtc, limit: '20', sort: 'recommended' })
  if (quantity) q.set('quantity', String(quantity))
  const found = await call(user, 'provider search', 'read', 'GET', `/providers/search?${q}`, { auth: false })
  const cards = (found.body?.items ?? []).filter((c) => c.freeAtSlot)
  return cards.length ? { service, slot, quantity, card: pick(cards) } : null
}

async function viewProvider(user, choice) {
  await call(user, 'provider profile', 'read', 'GET', `/providers/${choice.card.providerId}`, { auth: false })
  const from = new Date(Date.now() + 86_400_000).toISOString().slice(0, 10) // dates, as the website sends
  const to = new Date(Date.now() + 14 * 86_400_000).toISOString().slice(0, 10)
  const q = new URLSearchParams({ serviceId: choice.service.serviceId, wardId: String(user.wardId), from, to, limit: '5' })
  if (choice.quantity) q.set('quantity', String(choice.quantity))
  await call(user, 'provider free times', 'read', 'GET', `/providers/${choice.card.providerId}/availability?${q}`,
    { auth: false })
}

async function book(user, choice) {
  const input = { serviceId: choice.service.serviceId, providerId: choice.card.providerId, addressId: user.addressId,
    slotStartUtc: choice.slot.slotStartUtc, slotEndUtc: choice.slot.slotEndUtc }
  if (choice.quantity) input.quantity = choice.quantity
  const preview = await call(user, 'price preview', 'read', 'POST', '/bookings/price-preview', { body: input })
  if (preview.status !== 200) return
  const created = await call(user, 'booking request', 'write', 'POST', '/bookings', {
    key: randomUUID(),
    body: { ...input, description: 'Load test booking (sample).', uploadIds: [], paymentMethod: 'Cash',
      expectedEstimatedTotal: preview.body.estimatedTotal },
  })
  if (created.status === 201 || created.status === 200) {
    user.bookings.push(created.body.publicId)
    user.booked++
  }
}

async function myBookings(user) {
  const list = await call(user, 'my bookings', 'read', 'GET', `/bookings?group=upcoming&limit=20`)
  const ids = (list.body?.items ?? []).map((b) => b.publicId)
  if (ids.length) {
    const id = pick(ids)
    await call(user, 'booking detail', 'read', 'GET', `/bookings/${id}`)
    if (Math.random() < 0.3) await call(user, 'booking timeline', 'read', 'GET', `/bookings/${id}/timeline?limit=50`)
  }
}

async function oneVisit(user) {
  const roll = Math.random()
  if (roll < 0.15) {
    await myBookings(user)
  } else if (roll < 0.2) {
    await call(user, 'notifications', 'read', 'GET', '/notifications?side=Customer&limit=20')
  } else if (roll < 0.25) {
    await call(user, 'catalog categories', 'read', 'GET', '/catalog/categories', { auth: false })
  } else {
    const choice = await search(user)
    if (!choice) return
    if (Math.random() < 0.6) await viewProvider(user, choice)
    if (user.booked < user.bookingBudget && Math.random() < 0.25) await book(user, choice)
  }
}

// ---------- the run ----------
function percentile(sorted, p) {
  if (sorted.length === 0) return 0
  return sorted[Math.min(sorted.length - 1, Math.ceil((p / 100) * sorted.length) - 1)]
}

function report(totalSeconds, signInFailures) {
  const rows = []
  for (const s of samples.values()) {
    const sorted = [...s.times].sort((a, b) => a - b)
    const serverErrors = Object.entries(s.statuses)
      .filter(([status]) => !/^[1-4]\d\d$/.test(status)).reduce((sum, [, n]) => sum + n, 0)
    const limit = s.kind === 'write' ? 1000 : 500
    rows.push({
      phase: s.phase, name: s.name, kind: s.kind, count: sorted.length,
      p50: Math.round(percentile(sorted, 50)), p95: Math.round(percentile(sorted, 95)),
      p99: Math.round(percentile(sorted, 99)), max: Math.round(sorted.at(-1) ?? 0),
      statuses: s.statuses, serverErrors, target: limit, meetsTarget: percentile(sorted, 95) < limit,
    })
  }
  rows.sort((a, b) => a.phase.localeCompare(b.phase) || b.p95 - a.p95)
  const steady = rows.filter((r) => r.phase === 'steady')
  const all = (kind) => steady.filter((r) => r.kind === kind).flatMap((r) => samples.get(`steady:${r.name}`).times)
    .sort((a, b) => a - b)
  const reads = all('read')
  const writes = all('write')
  const summary = {
    users: USERS, steadySeconds: STEADY_SECONDS, totalSeconds: Math.round(totalSeconds), signInFailures,
    steadyRequests: reads.length + writes.length,
    requestsPerSecond: Math.round(((reads.length + writes.length) / STEADY_SECONDS) * 10) / 10,
    readP95: Math.round(percentile(reads, 95)), writeP95: Math.round(percentile(writes, 95)),
    serverErrors: steady.reduce((sum, r) => sum + r.serverErrors, 0),
  }
  summary.passed = summary.readP95 < 500 && summary.writeP95 < 1000 && summary.serverErrors === 0
    && steady.every((r) => r.meetsTarget || r.count < 20)
  writeFileSync(OUT, JSON.stringify({ summary, rows }, null, 2))

  console.log('\nphase   kind   count   p50   p95   p99   max  target  request (statuses)')
  for (const r of rows) {
    console.log(`${r.phase.padEnd(7)} ${r.kind.padEnd(5)} ${String(r.count).padStart(6)} ${String(r.p50).padStart(5)} `
      + `${String(r.p95).padStart(5)} ${String(r.p99).padStart(5)} ${String(r.max).padStart(5)}  `
      + `${r.meetsTarget ? ' ok ' : 'SLOW'}    ${r.name} ${JSON.stringify(r.statuses)}`)
  }
  console.log('\nSummary:', JSON.stringify(summary))
  return summary.passed
}

async function main() {
  const started = performance.now()
  await loadWorld()
  const users = Array.from({ length: USERS }, (_, i) => ({
    n: i + 1, phone: `+${PHONE_START + i}`, deviceId: randomUUID(),
    ip: `10.${100 + Math.floor(i / 250)}.${1 + (i % 250)}.1`, // one address each, like real phones
    token: null, bookings: [], booked: 0, bookingBudget: BOOKINGS_PER_USER,
  }))

  // Sign in: everyone arrives during the ramp-up (measured as phase "signin").
  phase = 'signin'
  let signInFailures = 0
  await Promise.all(users.map(async (user, i) => {
    await sleep((RAMP_SECONDS * 1000 * i) / USERS)
    try {
      await signIn(user)
    } catch (error) {
      signInFailures++
      user.failed = String(error.message ?? error)
    }
  }))
  const active = users.filter((u) => u.token)
  console.log(`Signed in ${active.length} of ${USERS} in ${Math.round((performance.now() - started) / 1000)} s.`
    + (signInFailures ? ` First failure: ${users.find((u) => u.failed)?.failed}` : ''))

  // Steady load: all signed-in customers at once.
  phase = 'steady'
  const endAt = Date.now() + STEADY_SECONDS * 1000
  await Promise.all(active.map(async (user) => {
    await sleep(Math.random() * THINK_MS[1])
    while (Date.now() < endAt) {
      await oneVisit(user)
      await think()
    }
  }))

  const passed = report((performance.now() - started) / 1000, signInFailures)
  process.exit(passed ? 0 : 1)
}

main().catch((error) => {
  console.error(error)
  process.exit(2)
})
