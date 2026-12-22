import type { TFunction } from 'i18next'
import type { DayHours } from '../api/applications'

/** Weekly hours helpers shared by the sign-up step (P-07) and the hours settings page (step 6.3). */
export const weekDays = [0, 1, 2, 3, 4, 5, 6]

/** Every half hour of the day, "00:00" … "23:30" (the API takes 30-minute steps). */
export const halfHours = Array.from({ length: 48 }, (_, i) => `${String(Math.floor(i / 2)).padStart(2, '0')}:${i % 2 ? '30' : '00'}`)

/** Sunday–Friday 09:00–17:00, Saturday off: a common Nepal working week to start from. */
export const starterWeek: DayHours[] = weekDays.map((d) => ({ dayOfWeek: d, ranges: d === 6 ? [] : [{ start: '09:00', end: '17:00' }] }))

/** All seven days in order, filling days the API left out as days off. */
export const fullWeek = (saved: DayHours[]): DayHours[] =>
  weekDays.map((d) => saved.find((s) => s.dayOfWeek === d) ?? { dayOfWeek: d, ranges: [] })

/** The day's name in the page language (0 = Sunday). */
export const dayName = (dayOfWeek: number, language: string) =>
  new Intl.DateTimeFormat(language === 'ne' ? 'ne-NP' : 'en-GB', { weekday: 'long', timeZone: 'UTC' })
    .format(new Date(Date.UTC(2024, 0, 7 + dayOfWeek))) // 7 Jan 2024 was a Sunday.

/** What is wrong with the week, or null: at least one working time, ends after starts, no overlaps. */
export function weekProblem(week: DayHours[], t: TFunction, language: string): string | null {
  if (week.every((d) => d.ranges.length === 0)) return t('apply.hours.needOne')
  for (const d of week) {
    const sorted = [...d.ranges].sort((a, b) => a.start.localeCompare(b.start))
    if (sorted.some((r) => r.end <= r.start)) return t('apply.hours.endBeforeStart', { day: dayName(d.dayOfWeek, language) })
    if (sorted.some((r, i) => i > 0 && r.start < sorted[i - 1].end)) return t('apply.hours.overlap', { day: dayName(d.dayOfWeek, language) })
  }
  return null
}
