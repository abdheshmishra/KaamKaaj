/** A photo picked in PhotoPicker: uploading, uploaded (with its uploadId) or failed (kept for retry). */
export interface PickedPhoto {
  key: string
  name: string
  previewUrl?: string
  uploadId?: string
  status: 'uploading' | 'done' | 'failed'
  error?: string
  file?: Blob
}

/** Photos still uploading or failed block sending (C-05: uploads must finish first). */
export function photosReady(photos: PickedPhoto[]): boolean {
  return photos.every((p) => p.status === 'done')
}
