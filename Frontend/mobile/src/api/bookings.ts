import { Platform } from 'react-native'
import { api, newIdempotencyKey } from './client'
import type { PriceBasis } from './catalog'

/** Customer booking calls used by the app so far (step 7.2: price preview, send, photo uploads). */
export type PaymentMethod = 'Cash' | 'Online'

export interface PricePreview {
  priceBasis: PriceBasis
  unitPrice: number
  quantity: number | null
  unitName: string | null
  lines: { label: string; amount: number }[]
  estimatedTotal: number
  visitFee: number | null
  visitFeeDisclosure: string | null
  isStartingPrice: boolean
  paymentTiming: string
  cancellation: { freeUntil: string; feeAfter: number }
  responseWindowMinutes: number
  providerResponseDueAtUtc: string
}

export interface PreviewInput {
  serviceId: string
  providerId: string
  addressId: string
  slotStartUtc: string
  slotEndUtc: string
  quantity?: number
}

export interface CreateInput extends PreviewInput {
  description: string
  uploadIds: string[]
  paymentMethod: PaymentMethod
  expectedEstimatedTotal: number
}

export interface BookingSummary { publicId: string; bookingNumber: string; status: string; allowedActions: string[] }

export interface Upload { uploadId: string; contentType: string; sizeBytes: number }

/** A photo on the phone: its local address, file name and type (from the image picker). */
export interface LocalPhoto { uri: string; name: string; type: string }

export const bookingsApi = {
  preview: (input: PreviewInput) => api<PricePreview>('/bookings/price-preview', { method: 'POST', body: input }),
  create: (input: CreateInput, idempotencyKey: string) =>
    api<BookingSummary>('/bookings', { method: 'POST', body: input, idempotencyKey }),
  upload: async (photo: LocalPhoto, purpose: 'BookingPhoto' | 'CaseEvidence' | 'WorkEvidence') => {
    const form = new FormData()
    form.append('purpose', purpose)
    if (Platform.OS === 'web') {
      // In the browser view the picker gives a blob: or data: address; send the bytes.
      const blob = await (await fetch(photo.uri)).blob()
      form.append('file', blob, photo.name)
    } else {
      // React Native reads the file from its address while sending.
      form.append('file', { uri: photo.uri, name: photo.name, type: photo.type } as unknown as Blob)
    }
    return api<Upload>('/uploads', { method: 'POST', body: form, idempotencyKey: newIdempotencyKey() })
  },
}
