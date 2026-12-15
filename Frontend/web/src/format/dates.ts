import NepaliDate from 'nepali-date-converter'
import { formatTime, nepalDateOf } from './format'

/** Dates that need the Bikram Sambat calendar (D-024). Kept apart so pages without dates don't load the converter. */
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
