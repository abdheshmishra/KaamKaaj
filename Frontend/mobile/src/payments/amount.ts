import { westernDigits } from '../i18n'

/**
 * A typed amount in rupees: Western or Devanagari digits, commas allowed, more than 0, at most 2 decimals.
 * Null when it isn't one.
 */
export function parseAmount(text: string): number | null {
  const plain = westernDigits(text).replace(/[,\s]/g, '')
  if (!/^\d+(\.\d{1,2})?$/.test(plain)) return null
  const value = Number(plain)
  return value > 0 ? value : null
}
