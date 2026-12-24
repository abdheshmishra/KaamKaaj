import { ApiError } from '../api/client'

export interface ReasonOption { code: string; label: string }

export const loggedNotice = 'This action is logged with your name, the time and your IP address.'

/** True for the answers that mean "someone changed this since you opened it". */
export function isConflict(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 412 || error.status === 409)
}
