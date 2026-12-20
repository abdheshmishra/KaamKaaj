import type { TFunction } from 'i18next'
import type { TeamMember } from '../../api/company'

/** Why a member can't be given jobs right now, or that they can (FR-COM-014). */
export function readiness(t: TFunction, m: TeamMember): { ready: boolean; text: string } {
  if (m.status !== 'Active') return { ready: false, text: t('company.ready.removed') }
  if (!m.canBeAssigned) return { ready: false, text: t('company.ready.idNotApproved') }
  if (!m.isOnDuty) return { ready: false, text: t('company.ready.offDuty') }
  if (m.dayOffToday) return { ready: false, text: t('company.ready.dayOff') }
  return { ready: true, text: t('company.ready.yes') }
}

export const teamKey = ['work', 'team'] as const
