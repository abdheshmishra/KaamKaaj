/**
 * The booking being put together (C-05 → C-06 → C-08). Kept in this browser tab only (sessionStorage), so it survives
 * the sign-in gate but not closing the tab. Nothing is sent to the server until the booking is confirmed.
 */
export interface BookingDraft {
  serviceId: string
  wardId: number
  addressId?: string
  date: string
  slotStartUtc: string
  slotEndUtc: string
  quantity?: number
}

const key = 'wm.bookingDraft'

export function saveDraft(draft: BookingDraft): void {
  try {
    sessionStorage.setItem(key, JSON.stringify(draft))
  } catch {
    // Storage blocked: the URL still carries what the provider search needs.
  }
}

export function loadDraft(serviceId: string): BookingDraft | null {
  try {
    const draft = JSON.parse(sessionStorage.getItem(key) ?? 'null') as BookingDraft | null
    return draft?.serviceId === serviceId ? draft : null
  } catch {
    return null
  }
}

/** The provider search address for a draft: what C-06 needs, in the URL so results can be reloaded or shared. */
export function providersUrl(draft: BookingDraft): string {
  const params = new URLSearchParams({
    wardId: String(draft.wardId), start: draft.slotStartUtc, end: draft.slotEndUtc,
  })
  if (draft.quantity) params.set('quantity', String(draft.quantity))
  return `/services/${draft.serviceId}/providers?${params.toString()}`
}
