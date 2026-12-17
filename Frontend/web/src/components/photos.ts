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

/** A local preview link; a missing preview never stops the upload. */
export function previewOf(blob: Blob): string | undefined {
  try {
    return URL.createObjectURL(blob)
  } catch {
    return undefined
  }
}

/** Resizes to at most 1600 px on the long side as JPEG; keeps the original when the browser can't. */
export async function shrink(file: File): Promise<Blob> {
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
