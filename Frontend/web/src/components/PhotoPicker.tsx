import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi } from '../api/bookings'
import { localDigits } from '../i18n'
import { errorText } from './errorText'
import { formStyles } from './formStyles'
import styles from './PhotoPicker.module.css'
import type { PickedPhoto } from './photos'

const maxBytes = 8 * 1024 * 1024 // Server limit for images (FilesOptions.MaxImageBytes).
const types = ['image/jpeg', 'image/png', 'image/webp']

/**
 * Up to `max` photos, each shrunk on the device before upload (NFR-PERF-003) and uploaded straight away, with
 * per-photo progress, retry and remove. The server checks the file again and strips location data.
 */
export function PhotoPicker({ photos, onChange, purpose, max = 5, label }: {
  photos: PickedPhoto[]
  onChange: (update: (photos: PickedPhoto[]) => PickedPhoto[]) => void
  purpose: 'BookingPhoto' | 'CaseEvidence'
  max?: number
  label: string
}) {
  const { t, i18n } = useTranslation()
  const input = useRef<HTMLInputElement>(null)
  const [problem, setProblem] = useState<string | null>(null)

  async function upload(photo: PickedPhoto) {
    const set = (patch: Partial<PickedPhoto>) => onChange((all) => all.map((p) => (p.key === photo.key ? { ...p, ...patch } : p)))
    set({ status: 'uploading', error: undefined })
    try {
      const result = await bookingsApi.upload(photo.file!, photo.name, purpose)
      set({ status: 'done', uploadId: result.uploadId, file: undefined })
    } catch (error) {
      set({ status: 'failed', error: errorText(t, error) })
    }
  }

  async function add(files: FileList | null) {
    setProblem(null)
    if (!files) return
    const room = max - photos.length
    const chosen = Array.from(files)
    if (chosen.length > room) setProblem(t('photos.tooMany', { max: localDigits(max, i18n.language) }))
    for (const file of chosen.slice(0, Math.max(room, 0))) {
      if (!types.includes(file.type)) {
        setProblem(t('photos.wrongType'))
        continue
      }
      const small = await shrink(file)
      if (small.size > maxBytes) {
        setProblem(t('photos.tooBig', { mb: localDigits(8, i18n.language) }))
        continue
      }
      const photo: PickedPhoto = {
        key: crypto.randomUUID(), name: file.name, status: 'uploading', file: small,
        previewUrl: previewOf(small),
      }
      onChange((all) => [...all, photo])
      void upload(photo)
    }
    if (input.current) input.current.value = ''
  }

  return (
    <div className={formStyles.field}>
      <span className={formStyles.label}>{label}</span>
      <span className={formStyles.helper}>{t('photos.helper', { max: localDigits(max, i18n.language), mb: localDigits(8, i18n.language) })}</span>
      {photos.length > 0 && (
        <ul className={styles.list}>
          {photos.map((p) => (
            <li key={p.key} className={styles.item}>
              {p.previewUrl ? <img src={p.previewUrl} alt="" className={styles.thumb} /> : <span className={styles.thumb} aria-hidden="true">🖼</span>}
              <span className={styles.name}>
                {p.name}
                <small className={p.status === 'failed' ? formStyles.error : formStyles.helper}>
                  {p.status === 'uploading' ? t('photos.uploading') : p.status === 'failed' ? `${t('photos.failed')} ${p.error ?? ''}` : t('photos.uploaded')}
                </small>
              </span>
              {p.status === 'failed' && p.file && (
                <button type="button" className={formStyles.linkButton} onClick={() => void upload(p)}>{t('common.retry')}</button>
              )}
              <button type="button" className={formStyles.linkButton} aria-label={t('photos.removeNamed', { name: p.name })}
                onClick={() => { if (p.previewUrl) URL.revokeObjectURL(p.previewUrl); onChange((all) => all.filter((x) => x.key !== p.key)) }}>{t('photos.remove')}</button>
            </li>
          ))}
        </ul>
      )}
      {photos.length < max && (
        <label className={styles.add}>
          <input ref={input} type="file" accept={types.join(',')} multiple className={styles.file}
            onChange={(e) => void add(e.target.files)} />
          {t('photos.add')}
        </label>
      )}
      {problem && <span className={formStyles.error} role="alert">{problem}</span>}
    </div>
  )
}

/** A local preview link; a missing preview never stops the upload. */
function previewOf(blob: Blob): string | undefined {
  try {
    return URL.createObjectURL(blob)
  } catch {
    return undefined
  }
}

/** Resizes to at most 1600 px on the long side as JPEG; keeps the original when the browser can't. */
async function shrink(file: File): Promise<Blob> {
  try {
    const bitmap = await createImageBitmap(file)
    const scale = Math.min(1, 1600 / Math.max(bitmap.width, bitmap.height))
    if (scale === 1 && file.size < 1024 * 1024) return file
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(bitmap.width * scale)
    canvas.height = Math.round(bitmap.height * scale)
    canvas.getContext('2d')!.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.82))
    return blob && blob.size < file.size ? blob : file
  } catch {
    return file
  }
}
