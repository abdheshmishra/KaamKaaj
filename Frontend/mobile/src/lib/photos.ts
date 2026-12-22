/** A photo picked here: uploading, uploaded (with its uploadId) or failed (kept for "Try again"). */
export interface PickedPhoto {
  key: string
  name: string
  uri: string
  type: string
  uploadId?: string
  status: 'uploading' | 'done' | 'failed'
  /** 0…1 while uploading, for the progress bar. */
  progress?: number
  error?: string
}

/** Photos still uploading or failed block sending (C-05: uploads must finish first). */
export const photosReady = (photos: PickedPhoto[]) => photos.every((p) => p.status === 'done')
