import type { Hub, HubHandlers } from '../realtime/hub'

/**
 * Stands in for the live-update hub in every test (setup.ts): records connections and calls, and lets a test send an
 * event as the server would.
 */
export const fakeHub = {
  handlers: null as HubHandlers | null,
  connected: false,
  invoked: [] as { method: string; args: unknown[] }[],
  starts: 0,
  /** The server sends an event. */
  emit(name: string, payload: Record<string, unknown>) {
    fakeHub.handlers?.onEvent(name, payload)
  },
  reset() {
    fakeHub.handlers = null
    fakeHub.connected = false
    fakeHub.invoked = []
    fakeHub.starts = 0
  },
}

export function createFakeHub(_token: () => Promise<string>, handlers: HubHandlers): Hub {
  fakeHub.handlers = handlers
  return {
    start: async () => { fakeHub.starts += 1; fakeHub.connected = true },
    stop: async () => { fakeHub.connected = false },
    invoke: async (method, ...args) => { fakeHub.invoked.push({ method, args }) },
    isConnected: () => fakeHub.connected,
  }
}
