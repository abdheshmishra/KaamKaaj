import type { TFunction } from 'i18next'
import { ApiError } from '../../api/client'
import { errorText } from '../../components/errorText'

/** Codes with their own words on the job and quote pages; the rest use the general messages. */
const known = new Set([
  'ALREADY_ACCEPTED', 'INVALID_STATE_TRANSITION', 'RESPONSE_WINDOW_EXPIRED', 'SLOT_TAKEN', 'PROVIDER_UNAVAILABLE',
  'ALREADY_RESPONDED', 'JOB_REQUEST_CLOSED', 'VALIDITY_OUT_OF_RANGE', 'QUOTE_EXPIRED', 'QUOTE_SUPERSEDED',
  'QUOTE_NOT_AVAILABLE', 'OFFER_NOT_AVAILABLE', 'INSPECTION_NOT_OFFERED', 'QUOTE_EXISTS', 'EXTRA_WORK_QUOTE_PENDING',
  'QUOTE_BELOW_STARTING_PRICE', 'PROVIDER_NOT_APPROVED',
])

/** What went wrong with an answer, a price or an offer, in the provider's words. */
export function jobErrorText(t: TFunction, error: unknown): string {
  if (error instanceof ApiError && known.has(error.code)) return t(`jobs.error.${error.code}`)
  if (error instanceof ApiError && (error.status === 400 || error.status === 422) && Object.keys(error.fieldErrors).length > 0) {
    return t('apply.error.checkFields')
  }
  return errorText(t, error)
}

/** A conflict means the job or request moved on: the page reloads to show where it is now. */
export const isConflict = (error: unknown) => error instanceof ApiError && (error.status === 409 || error.status === 410)
