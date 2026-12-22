import type { TFunction } from 'i18next'
import { ApiError } from '../api/client'
import { localDigits } from '../i18n'
import { errorText } from '../lib/errorText'

/** Choices for "years of experience" (0–40). */
export function yearOptions(t: TFunction, language: string) {
  return Array.from({ length: 41 }, (_, n) => ({ value: String(n), label: t('apply.services.yearsValue', { count: n, n: localDigits(n, language) }) }))
}

/** Message for a failed step save. */
export function stepErrorText(t: TFunction, error: unknown): string {
  if (error instanceof ApiError) {
    if (error.code === 'COMPANY_ALREADY_REGISTERED') return t('apply.error.companyRegistered')
    if (error.code === 'INVALID_STATE_TRANSITION') return t('apply.error.notEditable')
    if (error.code === 'RATE_OUT_OF_RANGE') return t('apply.error.rateRange')
    if (error.status === 422 || error.status === 400) return t('apply.error.checkFields')
  }
  return errorText(t, error)
}
