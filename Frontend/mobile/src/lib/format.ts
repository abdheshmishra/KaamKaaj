import NepaliDate from 'nepali-date-converter'
import { localDigits } from '../i18n'

const zone = 'Asia/Kathmandu'
const nepalOffsetMinutes = 345

/** "Rs. 1,500" / "रु. १,५००" with Nepali (lakh) grouping (SCREEN_SPECS conventions, Money component). */
export function formatMoney(amount: number, language: string): string {
  const grouped = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 }).format(amount)
  return language === 'ne' ? `रु. ${localDigits(grouped, 'ne')}` : `Rs. ${grouped}`
}

export function formatNumber(value: number, language: string): string {
  return localDigits(new Intl.NumberFormat('en-IN', { maximumFractionDigits: 1 }).format(value), language)
}

/** Today's date in Kathmandu as "YYYY-MM-DD" (D-024: everything is in Nepal time). */
export function nepalToday(now = Date.now()): string {
  return new Date(now + nepalOffsetMinutes * 60_000).toISOString().slice(0, 10)
}

/** Adds days to a "YYYY-MM-DD" date. */
export function addDays(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

/** A moment shown as Kathmandu clock time: "2:00 PM" / "२:०० PM". */
export function formatTime(utcIso: string, language: string): string {
  const text = new Intl.DateTimeFormat('en-US', { hour: 'numeric', minute: '2-digit', timeZone: zone }).format(new Date(utcIso))
  return localDigits(text, language)
}

/** The Kathmandu date ("YYYY-MM-DD") of a UTC moment. */
export function nepalDateOf(utcIso: string): string {
  return new Date(Date.parse(utcIso) + nepalOffsetMinutes * 60_000).toISOString().slice(0, 10)
}

/** Bikram Sambat dates (D-024). */
function bs(isoDate: string): NepaliDate {
  const [y, m, d] = isoDate.split('-').map(Number)
  return new NepaliDate(new Date(y, m - 1, d))
}

/**
 * A calendar day for chips and headings. English: "Tue 15 Dec". Nepali: BS first, AD after (D-024):
 * "मंगलबार २९ मंसिर (15 Dec)".
 */
export function formatDay(isoDate: string, language: string): string {
  const ad = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', timeZone: 'UTC' })
    .format(new Date(`${isoDate}T00:00:00Z`))
  if (language !== 'ne') {
    const weekday = new Intl.DateTimeFormat('en-GB', { weekday: 'short', timeZone: 'UTC' }).format(new Date(`${isoDate}T00:00:00Z`))
    return `${weekday} ${ad}`
  }
  return `${bs(isoDate).format('ddd D MMMM', 'np')} (${ad})`
}

/** "Tue 15 Dec, 2:00 PM" (Nepali: BS day first). */
export function formatDayTime(utcIso: string, language: string): string {
  return `${formatDay(nepalDateOf(utcIso), language)}, ${formatTime(utcIso, language)}`
}

/** "Dec 2025" / BS month and year in Nepali, for "Member since". */
export function formatMonthYear(isoDate: string, language: string): string {
  if (language === 'ne') return bs(isoDate).format('MMMM YYYY', 'np')
  return new Intl.DateTimeFormat('en-GB', { month: 'long', year: 'numeric', timeZone: 'UTC' })
    .format(new Date(`${isoDate}T00:00:00Z`))
}
