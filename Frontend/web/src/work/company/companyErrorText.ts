import type { TFunction } from 'i18next'
import { ApiError } from '../../api/client'
import { jobErrorText } from '../jobs/jobErrorText'

/** Codes with their own words on the team, invitation and assign pages. */
const known = new Set([
  'INVITATION_ALREADY_PENDING', 'INVITEE_NOT_ELIGIBLE', 'INVITATION_NOT_PENDING', 'INVITATION_PHONE_MISMATCH',
  'MEMBER_HAS_JOBS', 'ALREADY_ASSIGNED', 'PROVIDER_IDENTITY_CONFLICT', 'MEMBER_NOT_ASSIGNED',
])

/** What went wrong, in the company admin's (or invited person's) words. */
export function companyErrorText(t: TFunction, error: unknown): string {
  if (error instanceof ApiError && error.code === 'MEMBER_NOT_ELIGIBLE') {
    return t(`company.notEligible.${String(error.details.reason ?? '')}`, { defaultValue: t('company.notEligible.other') })
  }
  if (error instanceof ApiError && known.has(error.code)) return t(`company.error.${error.code}`)
  return jobErrorText(t, error)
}
