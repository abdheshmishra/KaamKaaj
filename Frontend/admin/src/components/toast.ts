import { useSyncExternalStore } from 'react'

export interface Toast { id: number; message: string; tone: 'success' | 'info' }

let toasts: Toast[] = []
let next = 1
const listeners = new Set<() => void>()

function publish(value: Toast[]) {
  toasts = value
  listeners.forEach((listener) => listener())
}

/** A short confirmation at the bottom of the screen ("Category saved"), gone after 4 seconds. */
export function showToast(message: string, tone: Toast['tone'] = 'success') {
  const toast = { id: next++, message, tone }
  publish([...toasts, toast])
  setTimeout(() => publish(toasts.filter((t) => t.id !== toast.id)), 4000)
}

export function useToasts(): Toast[] {
  return useSyncExternalStore((l) => {
    listeners.add(l)
    return () => listeners.delete(l)
  }, () => toasts, () => toasts)
}
