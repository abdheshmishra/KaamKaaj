import { addDays, nepalToday } from '../../format/format'

export type Period = 'thisWeek' | 'lastWeek' | 'thisMonth' | 'custom'

/** Payout weeks run Friday to Thursday (D-014, FR-PAY-022); dates are Nepal dates (yyyy-mm-dd). */
export function periodRange(period: Exclude<Period, 'custom'>, today = nepalToday()): { from: string; to: string } {
  const day = new Date(`${today}T00:00:00Z`).getUTCDay() // 0 Sunday … 5 Friday
  const sinceFriday = (day - 5 + 7) % 7
  const weekStart = addDays(today, -sinceFriday)
  if (period === 'thisWeek') return { from: weekStart, to: today }
  if (period === 'lastWeek') return { from: addDays(weekStart, -7), to: addDays(weekStart, -1) }
  return { from: `${today.slice(0, 8)}01`, to: today }
}
