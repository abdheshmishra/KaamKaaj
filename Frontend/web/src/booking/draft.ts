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
  description?: string
  photos?: { uploadId: string; name: string }[]
  providerId?: string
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

/** Merges changes into the saved draft for this service. */
export function updateDraft(serviceId: string, patch: Partial<BookingDraft>): BookingDraft | null {
  const draft = loadDraft(serviceId)
  if (!draft) return null
  const next = { ...draft, ...patch }
  saveDraft(next)
  return next
}

export function clearDraft(): void {
  try {
    sessionStorage.removeItem(key)
  } catch {
    // Nothing to clear.
  }
}

/**
 * Keeps the chosen provider and returns the review page address. Works from a provider-results context string
 * (service, wardId, start, end, quantity) even when this tab has no draft yet, e.g. after opening a shared link.
 */
export function chooseProvider(context: string, providerId: string): string {
  const params = new URLSearchParams(context)
  const serviceId = params.get('service') ?? ''
  const fromLink: BookingDraft = {
    serviceId, wardId: Number(params.get('wardId')), slotStartUtc: params.get('start') ?? '', slotEndUtc: params.get('end') ?? '',
    date: '', quantity: params.get('quantity') ? Number(params.get('quantity')) : undefined,
  }
  const draft = loadDraft(serviceId)
  const sameJob = draft && draft.wardId === fromLink.wardId && draft.slotStartUtc === fromLink.slotStartUtc
    && draft.quantity === fromLink.quantity
  saveDraft({ ...(sameJob ? draft : fromLink), providerId })
  return `/services/${serviceId}/confirm`
}
