import { useTranslation } from 'react-i18next'
import chip from '../../booking/StatusChip.module.css'

/** The member's ID check as a chip (FR-COM-005). The documents themselves are never shown to the company. */
export function IdCheckChip({ status }: { status: string }) {
  const { t } = useTranslation()
  const tone = status === 'Approved' ? 'success' : status === 'Rejected' ? 'danger'
    : status === 'ChangesRequested' || status === 'NotStarted' || status === 'Draft' ? 'warning' : 'info'
  return <span className={`${chip.chip} ${chip[tone]}`}>{t(`company.idCheck.${status}`, { defaultValue: status })}</span>
}
