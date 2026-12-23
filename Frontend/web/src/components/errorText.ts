import type { TFunction } from 'i18next'
import { ApiError } from '../api/client'
import { formatWait } from '../account/phone'

/** A sentence for a failed action, in the user's language. Server texts are English only, so codes are mapped here. */
export function errorText(t: TFunction, error: unknown): string {
  if (!(error instanceof ApiError)) return t('errors.generic')
  if (error.isNetwork) return t('errors.network')
  switch (error.code) {
    case 'RATE_LIMITED':
      return error.retryAfterSeconds
        ? t('errors.rateLimitedFor', { time: formatWait(error.retryAfterSeconds) })
        : t('errors.rateLimited')
    case 'CONCURRENCY_CONFLICT':
    case 'PRECONDITION_FAILED':
      return t('errors.changed')
    case 'ACCOUNT_RESTRICTED':
      return t('status.restrictedBlocked')
    case 'PAYMENT_VERIFICATION_PENDING':
      return t('errors.paymentPending')
    case 'SERVICE_UNAVAILABLE':
      return t('errors.unavailable')
    default:
      return error.status >= 500 ? t('errors.generic') : t('errors.checkAndRetry')
  }
}

/** The message for one field from a 400/422 answer (`errors: { fullName: ["REQUIRED"] }`), if any. */
export function fieldErrorText(t: TFunction, error: unknown, field: string): string | undefined {
  if (!(error instanceof ApiError)) return undefined
  const entry = Object.entries(error.fieldErrors).find(([key]) => key.toLowerCase() === field.toLowerCase())
  const code = entry?.[1]?.[0]
  if (!code) return undefined
  return t(`errors.field.${code}`, { defaultValue: t('errors.field.INVALID_VALUE') })
}
