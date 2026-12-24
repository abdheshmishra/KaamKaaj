const zone = 'Asia/Kathmandu'

/** "Tue, 2 Dec 2026 · 2:30 PM" in Kathmandu time (§0 of the admin screen specs). */
export function dateTime(utc: string | null | undefined): string {
  if (!utc) return '—'
  const at = new Date(utc)
  const day = new Intl.DateTimeFormat('en-GB', { timeZone: zone, weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' }).format(at)
  const time = new Intl.DateTimeFormat('en-US', { timeZone: zone, hour: 'numeric', minute: '2-digit' }).format(at)
  return `${day.replace(/,/g, '').replace(/^(\w+) /, '$1, ')} · ${time}`
}

/** "2 Dec 2026". */
export function date(value: string | null | undefined): string {
  if (!value) return '—'
  const at = value.length === 10 ? new Date(`${value}T00:00:00+05:45`) : new Date(value)
  return new Intl.DateTimeFormat('en-GB', { timeZone: zone, day: 'numeric', month: 'short', year: 'numeric' }).format(at)
}

/** Today's date in Kathmandu as yyyy-mm-dd. */
export function today(now: Date = new Date()): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: zone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(now)
}

export function addDays(day: string, days: number): string {
  const at = new Date(`${day}T00:00:00Z`)
  at.setUTCDate(at.getUTCDate() + days)
  return at.toISOString().slice(0, 10)
}

/** "Rs. 1,500" (whole rupees) or "Rs. 1,500.50". */
export function money(amount: number | null | undefined): string {
  if (amount === null || amount === undefined) return '—'
  return `Rs. ${amount.toLocaleString('en-IN', { minimumFractionDigits: Number.isInteger(amount) ? 0 : 2, maximumFractionDigits: 2 })}`
}

export function count(value: number | null | undefined): string {
  return (value ?? 0).toLocaleString('en-IN')
}

/** "45 min", "26 h", "3 d 4 h". */
export function age(minutes: number | null | undefined): string {
  if (minutes === null || minutes === undefined) return ''
  if (minutes < 60) return `${Math.max(0, Math.round(minutes))} min`
  const hours = Math.floor(minutes / 60)
  if (hours < 48) return `${hours} h`
  const days = Math.floor(hours / 24)
  const rest = hours % 24
  return rest ? `${days} d ${rest} h` : `${days} d`
}

export function ageSince(utc: string | null | undefined, now: Date = new Date()): string {
  if (!utc) return ''
  return age((now.getTime() - new Date(utc).getTime()) / 60000)
}

/** "UnderReview" → "Under review". */
export function words(code: string | null | undefined): string {
  if (!code) return ''
  const spaced = code.replace(/[-_.]/g, ' ').replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase()
  return spaced.charAt(0).toUpperCase() + spaced.slice(1)
}

/** Minutes from now until a UTC time (negative when it has passed). */
export function minutesUntil(utc: string, now: Date = new Date()): number {
  return (new Date(utc).getTime() - now.getTime()) / 60000
}
