import type { QueryClient } from '@tanstack/react-query'
import { refreshSession } from '../api/client'
import { session } from '../api/session'
import { keysFor } from './events'
import { createHub, type Hub } from './hub'

/**
 * Live updates for the website (step 8.3, D-098): one hub connection while someone is signed in. Events refresh the
 * matching cached data; after a break everything on screen is refreshed (events may have been missed). The pages'
 * own refresh timers stay as the fallback while the connection is down.
 */
const retryAfterCloseMs = 30_000
const stopDelayMs = 2_000

let hub: Hub | null = null
let client: QueryClient | null = null
let users = 0
let stopTimer: ReturnType<typeof setTimeout> | null = null
let retryTimer: ReturnType<typeof setTimeout> | null = null
const watched = new Map<string, number>()

/** The current token, refreshed first when it is about to run out (the hub checks it on every (re)connect). */
async function accessToken(): Promise<string> {
  const state = session.get()
  if (state.status === 'signedIn' && Date.parse(state.expiresAtUtc) - Date.now() < 60_000) await refreshSession()
  return session.accessToken() ?? ''
}

function join(bookingId: string) {
  // A booking the person isn't on answers NOT_FOUND; the page itself shows that.
  if (hub?.isConnected()) hub.invoke('JoinBooking', bookingId).catch(() => undefined)
}

async function connect() {
  if (hub || session.get().status !== 'signedIn') return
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
      retryTimer = setTimeout(() => { retryTimer = null; void connect() }, retryAfterCloseMs)
    },
  })
  hub = current
  try {
    await current.start()
    watched.forEach((_, bookingId) => join(bookingId))
  } catch {
    if (hub === current) {
      hub = null
      retryTimer = setTimeout(() => { retryTimer = null; void connect() }, retryAfterCloseMs)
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

session.subscribe(() => {
  if (users === 0) return
  if (session.get().status === 'signedIn') void connect()
  else disconnect()
})

/** A page shell is on screen: keep the connection open while at least one is (switching shells doesn't reconnect). */
export function openLive(queryClient: QueryClient): () => void {
  client = queryClient
  users += 1
  if (stopTimer) clearTimeout(stopTimer)
  stopTimer = null
  void connect()
  return () => {
    users -= 1
    if (users === 0) stopTimer = setTimeout(() => { stopTimer = null; disconnect() }, stopDelayMs)
  }
}

/** A booking's page is open: follow its changes. Returns the "page closed" function. */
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
  if (stopTimer) clearTimeout(stopTimer)
  stopTimer = null
  users = 0
  watched.clear()
}
