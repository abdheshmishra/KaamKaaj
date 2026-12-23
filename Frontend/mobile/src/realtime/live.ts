import type { QueryClient } from '@tanstack/react-query'
import { AppState } from 'react-native'
import { refreshIfStale } from '../api/client'
import { session } from '../api/session'
import { keysFor } from './events'
import { createHub, type Hub } from './hub'

/**
 * Live updates in the apps (step 8.4, D-099), as on the website (D-098): one hub connection while someone is signed in
 * and the app is in front. Events refresh the matching cached data; after a break (or the app coming back to the
 * front) everything on screen is refreshed, as events may have been missed. Screens keep their own refresh timers and
 * pull-to-refresh as the fallback. In the background the connection closes (the phone would cut it anyway; pushes
 * cover that time).
 */
const retryAfterCloseMs = 30_000

let hub: Hub | null = null
let client: QueryClient | null = null
let retryTimer: ReturnType<typeof setTimeout> | null = null
let inFront = AppState.currentState !== 'background'
const watched = new Map<string, number>()

/** The current token, renewed first when it is about to run out (the hub checks it on every (re)connect). */
async function accessToken(): Promise<string> {
  await refreshIfStale()
  return session.accessToken() ?? ''
}

function join(bookingId: string) {
  // A booking the person isn't on answers NOT_FOUND; the screen itself shows that.
  if (hub?.isConnected()) hub.invoke('JoinBooking', bookingId).catch(() => undefined)
}

function retryLater() {
  retryTimer = setTimeout(() => { retryTimer = null; void connect() }, retryAfterCloseMs)
}

async function connect() {
  if (hub || !client || !inFront || session.get().status !== 'signedIn') return
  const current: Hub = createHub(accessToken, {
    onEvent: (name, payload) => {
      for (const queryKey of keysFor(name, payload)) void client?.invalidateQueries({ queryKey })
    },
    onReconnected: () => {
      watched.forEach((_, bookingId) => join(bookingId))
      void client?.invalidateQueries()
    },
    onClosed: () => {
      if (hub !== current) return
      hub = null
      retryLater()
    },
  })
  hub = current
  try {
    await current.start()
    watched.forEach((_, bookingId) => join(bookingId))
  } catch {
    if (hub === current) {
      hub = null
      retryLater()
    }
  }
}

function disconnect() {
  if (retryTimer) clearTimeout(retryTimer)
  retryTimer = null
  const current = hub
  hub = null
  void current?.stop().catch(() => undefined)
}

/** App root: start live updates for this data cache. Returns the "stop" function. */
export function openLive(queryClient: QueryClient): () => void {
  client = queryClient
  const stopSession = session.subscribe(() => {
    if (session.get().status === 'signedIn') void connect()
    else disconnect()
  })
  const appState = AppState.addEventListener('change', (state) => {
    const front = state === 'active'
    if (front === inFront) return
    inFront = front
    if (front) {
      void connect()
      void client?.invalidateQueries() // events may have been missed meanwhile
    } else {
      disconnect()
    }
  })
  void connect()
  return () => {
    stopSession()
    appState?.remove() // (the test set-up's AppState returns nothing)
    disconnect()
    client = null
  }
}

/** A booking's screen is open: follow its changes. Returns the "screen closed" function. */
export function watchBooking(bookingId: string): () => void {
  watched.set(bookingId, (watched.get(bookingId) ?? 0) + 1)
  if (watched.get(bookingId) === 1) join(bookingId)
  return () => {
    const left = (watched.get(bookingId) ?? 1) - 1
    if (left > 0) { watched.set(bookingId, left); return }
    watched.delete(bookingId)
    if (hub?.isConnected()) hub.invoke('LeaveBooking', bookingId).catch(() => undefined)
  }
}

/** Tests only: forget everything. */
export function resetLive() {
  disconnect()
  client = null
  inFront = true
  watched.clear()
}
