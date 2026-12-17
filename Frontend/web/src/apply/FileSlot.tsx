import { useId, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi } from '../api/bookings'
import { errorText } from '../components/errorText'
import { formStyles } from '../components/formStyles'
import { previewOf, shrink } from '../components/photos'
import { localDigits } from '../i18n'
import styles from './Apply.module.css'

export interface SlotValue {
  /** New upload to send with the step. */
  uploadId?: string
  /** A file the application already holds (kept when nothing new is chosen). */
  existing?: boolean
  name?: string
  previewUrl?: string
}

const imageTypes = ['image/jpeg', 'image/png', 'image/webp']

/**
 * One file for a sign-up step (ID front, selfie, certificate…): uploaded straight away, private on the server.
 * Photos are shrunk on the device first; PDFs only where allowed (company documents, T-15).
 */
export function FileSlot({ label, helper, value, onChange, purpose, allowPdf = false, camera, error, disabled }: {
  label: string
  helper?: string
  value: SlotValue
  onChange: (value: SlotValue) => void
  purpose: 'KycDocument' | 'ProfilePhoto'
  allowPdf?: boolean
  /** Opens the camera on phones ("user" = front camera for a selfie). */
  camera?: 'user' | 'environment'
  error?: string
  disabled?: boolean
}) {
  const { t, i18n } = useTranslation()
  const id = useId()
  const input = useRef<HTMLInputElement>(null)
  const [state, setState] = useState<'idle' | 'uploading' | 'failed'>('idle')
  const [problem, setProblem] = useState<string | null>(null)
  const types = allowPdf ? [...imageTypes, 'application/pdf'] : imageTypes
  const maxMb = allowPdf ? 10 : 8

  async function pick(file: File | undefined) {
    setProblem(null)
    if (!file) return
    if (!types.includes(file.type)) {
      setProblem(t(allowPdf ? 'apply.file.wrongTypePdf' : 'photos.wrongType'))
      return
    }
    const body = file.type === 'application/pdf' ? file : await shrink(file)
    if (body.size > maxMb * 1024 * 1024) {
      setProblem(t('photos.tooBig', { mb: localDigits(maxMb, i18n.language) }))
      return
    }
    setState('uploading')
    try {
      const result = await bookingsApi.upload(body, file.name, purpose)
      onChange({ uploadId: result.uploadId, name: file.name, previewUrl: file.type === 'application/pdf' ? undefined : previewOf(body) })
      setState('idle')
    } catch (failure) {
      setState('failed')
      setProblem(errorText(t, failure))
    }
    if (input.current) input.current.value = ''
  }

  const has = !!value.uploadId || value.existing
  return (
    <div className={`${formStyles.field} ${styles.slot}`}>
      <span className={formStyles.label} id={`${id}-label`}>{label}</span>
      {helper && <span className={formStyles.helper}>{helper}</span>}
      <div className={styles.slotBody}>
        {value.previewUrl
          ? <img src={value.previewUrl} alt="" className={styles.slotThumb} />
          : <span className={styles.slotThumb} aria-hidden="true">{has ? '✓' : '+'}</span>}
        <span className={styles.slotText}>
          {state === 'uploading' ? t('photos.uploading')
            : value.uploadId ? t('apply.file.ready', { name: value.name ?? '' })
              : value.existing ? t('apply.file.onFile') : t('apply.file.none')}
        </span>
        {!disabled && (
          <label className={styles.slotButton}>
            <input ref={input} type="file" accept={types.join(',')} capture={camera} className={styles.fileInput}
              aria-labelledby={`${id}-label`} disabled={state === 'uploading'}
              onChange={(e) => void pick(e.target.files?.[0])} />
            {has ? t('apply.file.replace') : t('apply.file.choose')}
          </label>
        )}
      </div>
      {(problem || error) && <span className={formStyles.error} role="alert">{problem ?? error}</span>}
    </div>
  )
}
