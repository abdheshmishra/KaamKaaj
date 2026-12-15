import { describe, expect, it } from 'vitest'
import { formatDay } from './dates'
import { addDays, formatMoney, formatTime, nepalToday } from './format'

describe('money', () => {
  it('uses Nepali grouping and the right symbol', () => {
    expect(formatMoney(150000, 'en')).toBe('Rs. 1,50,000')
    expect(formatMoney(1500, 'ne')).toBe('रु. १,५००')
  })
})

describe('dates in Nepal time', () => {
  it('knows the Kathmandu date even when UTC is still on the day before', () => {
    expect(nepalToday(Date.parse('2026-12-14T19:00:00Z'))).toBe('2026-12-15') // 00:45 in Kathmandu.
    expect(nepalToday(Date.parse('2026-12-14T18:00:00Z'))).toBe('2026-12-14') // 23:45 in Kathmandu.
  })

  it('shows BS first with AD after in Nepali, AD in English', () => {
    expect(formatDay('2026-12-15', 'en')).toBe('Tue 15 Dec')
    expect(formatDay('2026-12-15', 'ne')).toBe('मंगलबार २९ मंसिर (15 Dec)')
  })

  it('shows clock times in Kathmandu', () => {
    expect(formatTime('2026-12-15T08:15:00Z', 'en')).toBe('2:00 PM')
    expect(formatTime('2026-12-15T08:15:00Z', 'ne')).toBe('२:०० PM')
  })

  it('adds days across month ends', () => {
    expect(addDays('2026-12-30', 3)).toBe('2027-01-02')
  })
})

describe('Nepali day numbers', () => {
  it('writes the BS day without a leading zero', () => {
    expect(formatDay('2026-12-16', 'ne')).toBe('बुधबार १ पौष (16 Dec)')
  })
})
