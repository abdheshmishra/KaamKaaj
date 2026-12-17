import type { JobView } from '../api/work'

export const dutyKey = ['work', 'duty'] as const
export const jobsKey = (view: JobView) => ['work', 'jobs', view] as const
