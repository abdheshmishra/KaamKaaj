// Prepares jobs for the payment flows (payments.sh, step 9.10): the dev customer books the given sample worker and
// the worker takes each job to "work handed in", all through the API in Development (sign-in codes from the dev SMS
// file). Prints one JSON line per job. Usage: node payments-setup.mjs <worker phone> Online Cash
import fs from 'node:fs'
import { randomUUID } from 'node:crypto'
const API = process.env.API ?? 'http://localhost:5080/api/v1'
const SMS = process.env.SMS ?? `${process.env.LOCALAPPDATA}/Temp/WorkerMarketplace/dev-sms.txt`
const [phone, ...methods] = process.argv.slice(2)
const lines = () => (fs.existsSync(SMS) ? fs.readFileSync(SMS, 'utf8').split('\n') : [])
const sleep = (ms) => new Promise((r) => setTimeout(r, ms))
async function call(token, verb, path, body, extra = {}) {
  const headers = { 'Content-Type': 'application/json', Accept: 'application/json', ...extra }
  if (token) headers.Authorization = `Bearer ${token}`
  if (verb !== 'GET') headers['Idempotency-Key'] = randomUUID()
  const r = await fetch(API + path, { method: verb, headers, body: body === undefined ? undefined : JSON.stringify(body) })
  const text = await r.text()
  const json = text ? JSON.parse(text) : {}
  if (!r.ok) throw new Error(`${verb} ${path} -> ${r.status} ${text.slice(0, 300)}`)
  return json
}
async function signIn(phone, app) {
  let before = Math.max(0, lines().length - 1)
  const send = () => call(null, 'POST', '/auth/send-otp', { purpose: 'Login', phone, deviceId: 'maestro-payments' })
  // One code a minute per number: after a recent code, wait and ask again (a used code can't be used twice).
  try { await send() } catch (e) { if (!String(e).includes('429')) throw e; await sleep(65_000); before = Math.max(0, lines().length - 1); await send() }
  let code
  for (let i = 0; i < 30 && !code; i++) {
    const hit = lines().slice(before).reverse().find((l) => l.includes(`to ${phone}:`) && /code is \d{6}/.test(l))
    code = hit?.match(/code is (\d{6})/)?.[1]
    if (!code) await sleep(500)
  }
  const s = await call(null, 'POST', '/auth/verify-otp', { purpose: 'Login', phone, code, app, deviceName: 'Payment check', platform: 'web', deviceId: 'maestro-payments' })
  return s.accessToken
}
const customer = await signIn('+9779800000151', 'CustomerWeb')
// For payments.sh's last check (the out/ folder is not in Git; the token is short-lived).
fs.mkdirSync('out', { recursive: true })
fs.writeFileSync('out/customer-token.txt', customer)
const address = (await call(customer, 'GET', '/me/addresses')).items[0]
const ward = address.ward.wardId
const worker = await signIn(phone, 'ProviderWeb')
const profile = await call(worker, 'GET', '/provider/profile')
const offered = await call(worker, 'GET', '/provider/services')
const svc = (offered.items ?? offered.services).find((x) => (x.bookingMode ?? 'Both') !== 'QuoteOnly' && (x.isActive ?? true))
const serviceId = svc.serviceId ?? svc.service?.serviceId
const today = new Date(Date.now() + 5.75 * 3600e3).toISOString().slice(0, 10)
const to = new Date(Date.now() + 5.75 * 3600e3 + 7 * 86400e3).toISOString().slice(0, 10)
const free = await call(null, 'GET', `/providers/${profile.providerId}/availability?serviceId=${serviceId}&wardId=${ward}&from=${today}&to=${to}&limit=20`)
const slots = [...free.items]
for (const method of methods) {
  // The next free time of the worker that the customer has no other booking at (SLOT_TAKEN otherwise).
  let input, preview
  while (!preview) {
    const slot = slots.shift()
    if (!slot) throw new Error(`${profile.displayName} has no free time left for a ${method} job`)
    input = { serviceId, providerId: profile.providerId, addressId: address.addressId, slotStartUtc: slot.slotStartUtc, slotEndUtc: slot.slotEndUtc, quantity: null }
    try { preview = await call(customer, 'POST', '/bookings/price-preview', input) } catch (e) { if (!String(e).includes('409')) throw e }
  }
  const booking = await call(customer, 'POST', '/bookings', { ...input, description: `Maestro payment check (${method})`, uploadIds: [], paymentMethod: method, expectedEstimatedTotal: preview.estimatedTotal })
  const id = booking.publicId
  await call(worker, 'POST', `/bookings/${id}/accept`)
  await call(worker, 'POST', `/bookings/${id}/start-travel`)
  const arrival = (await call(customer, 'GET', `/bookings/${id}/otp/arrival`)).code
  await call(worker, 'POST', `/bookings/${id}/verify-arrival`, { code: arrival })
  await call(worker, 'POST', `/bookings/${id}/start-work`)
  await call(worker, 'POST', `/bookings/${id}/submit-work`, { photoUploadIds: [], notes: 'Replaced the washer and checked for leaks.' })
  console.log(JSON.stringify({ method, bookingId: id, number: booking.bookingNumber, total: preview.estimatedTotal }))
}
