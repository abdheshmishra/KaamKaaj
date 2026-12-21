import { westernDigits } from '../i18n'

/**
 * Nepal mobile numbers: 10 digits starting 97 or 98 (A-01). Accepts spaces, dashes, a +977 prefix and Devanagari
 * digits; returns the 10 digits, or null when the number is not valid.
 */
export function normalisePhone(input: string): string | null {
  let digits = westernDigits(input).replace(/[\s-]/g, '')
  if (digits.startsWith('+977')) digits = digits.slice(4)
  else if (digits.startsWith('977') && digits.length === 13) digits = digits.slice(3)
  return /^9[78]\d{8}$/.test(digits) ? digits : null
}

/** "+977 98XX-XXX-XXX" style, for showing a number back to its owner. */
export function formatPhone(input: string | null | undefined): string {
  if (!input) return ''
  const digits = input.replace(/^\+977/, '')
  return /^\d{10}$/.test(digits)
    ? `+977 ${digits.slice(0, 4)}-${digits.slice(4, 7)}-${digits.slice(7)}`
    : input
}

/** "m:ss" for countdowns. */
export function formatWait(totalSeconds: number): string {
  const seconds = Math.max(0, Math.ceil(totalSeconds))
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`
}
