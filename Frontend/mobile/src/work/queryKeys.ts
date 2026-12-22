import type { JobView } from '../api/work'

export const dutyKey = ['work', 'duty'] as const
export const jobsKey = (view: JobView) => ['work', 'jobs', view] as const

/** Provider settings (step 6.3). Saving any of them can change the profile's "bookable" reasons. */
export const settingsKey = {
  profile: ['work', 'profile'] as const,
  preview: ['work', 'profile', 'preview'] as const,
  services: ['work', 'settings', 'services'] as const,
  areas: ['work', 'settings', 'areas'] as const,
  hours: (scope: string) => ['work', 'settings', 'hours', scope] as const,
  daysOff: (scope: string) => ['work', 'settings', 'days-off', scope] as const,
}

/** One booking, one quote request and the prices on a booking (step 6.4). */
export const jobKey = (bookingId: string) => ['work', 'job', bookingId] as const
export const jobQuotesKey = (bookingId: string) => ['work', 'job', bookingId, 'quotes'] as const
export const requestKey = (requestId: string) => ['work', 'request', requestId] as const
