import type { TFunction } from 'i18next'
import { ApiError } from '../../api/client'
import { errorText } from '../../components/errorText'

/** Message for a failed settings save: changed elsewhere (reloaded), out-of-range rate, field problems, or the usual. */
export function settingsErrorText(t: TFunction, error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 409 || error.status === 412) return t('settings.changedElsewhere')
    if (error.code === 'RATE_OUT_OF_RANGE') return t('apply.error.rateRange')
    if (error.status === 422 || error.status === 400) return t('apply.error.checkFields')
  }
  return errorText(t, error)
}
