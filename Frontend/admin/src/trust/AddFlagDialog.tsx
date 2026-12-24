import { useState } from 'react'
import { fraud } from '../api/endpoints'
import { SelectField, TextField } from '../components/Field'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { showToast } from '../components/toast'
import styles from '../components/Screens.module.css'

const flagTypePattern = /^[a-z][a-z0-9]*(-[a-z0-9]+)*$/

/** AD-12 "Add flag": raise a fraud flag by hand on a person, a provider or a booking. */
export function AddFlagDialog({ open, onClose, target, label, onDone }: {
  open: boolean
  onClose: () => void
  target: { subjectUserId?: string; providerId?: string; bookingId?: string }
  label: string
  onDone?: () => void
}) {
  const [flagType, setFlagType] = useState('')
  const [severity, setSeverity] = useState('Medium')
  const type = flagType.trim()
  const typeError = type && !flagTypePattern.test(type) ? 'Use lower-case words joined by hyphens, for example off-platform-payment.' : null

  return (
    <SensitiveDialog open={open} title="Add fraud flag" actionLabel="Add flag" textLabel="Why are you flagging this?"
      consequence={<>Flag <strong>{label}</strong> for the trust team to look at. Nothing is blocked by the flag itself.</>}
      canConfirm={!!type && !typeError}
      onClose={() => { setFlagType(''); setSeverity('Medium'); onClose() }}
      onConfirm={async (reason, key) => {
        await fraud.create({
          subjectUserId: target.subjectUserId ?? null, providerId: target.providerId ?? null, bookingId: target.bookingId ?? null,
          flagType: type, severity, reason,
        }, key)
        showToast('Fraud flag added')
        setFlagType('')
        onDone?.()
      }}>
      <div className={styles.fieldGap}>
        <TextField label="Flag type" value={flagType} onChange={(e) => setFlagType(e.target.value)} maxLength={50}
          placeholder="off-platform-payment" error={typeError} hint="A short code that groups similar flags." />
        <SelectField label="Severity" value={severity} onChange={(e) => setSeverity(e.target.value)}>
          <option value="Low">Low</option>
          <option value="Medium">Medium</option>
          <option value="High">High</option>
        </SelectField>
      </div>
    </SensitiveDialog>
  )
}
