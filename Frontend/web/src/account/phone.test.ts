import { describe, expect, it } from 'vitest'
import { formatPhone, formatWait, normalisePhone } from './phone'

describe('phone numbers', () => {
  it.each([
    ['9841234567', '9841234567'],
    ['984-123 4567', '9841234567'],
    ['+977 9741234567', '9741234567'],
    ['९८४१२३४५६७', '9841234567'],
  ])('accepts %s', (input, digits) => expect(normalisePhone(input)).toBe(digits))

  it.each(['984123456', '9641234567', '01-4412345', 'abc'])('refuses %s', (input) =>
    expect(normalisePhone(input)).toBeNull())

  it('formats a number back to its owner', () => {
    expect(formatPhone('+9779841234567')).toBe('+977 9841-234-567')
  })

  it('formats waits as m:ss', () => {
    expect(formatWait(42)).toBe('0:42')
    expect(formatWait(252.2)).toBe('4:13')
    expect(formatWait(-3)).toBe('0:00')
  })
})
