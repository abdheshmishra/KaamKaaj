import type { HubConnection } from '@microsoft/signalr'

/**
 * The thin layer over Microsoft's SignalR client (D-095), so tests can swap in a fake (src/test/fakeHub.ts).
 * `/hubs/realtime` is on the same origin as the page (Vite forwards it in development). The client library loads
 * only when someone is signed in, so visitors don't download it.
 */
export interface Hub {
  start(): Promise<void>
  stop(): Promise<void>
  invoke(method: string, ...args: unknown[]): Promise<void>
  isConnected(): boolean
}

export interface HubHandlers {
  onEvent(name: string, payload: Record<string, unknown>): void
  /** Back after a break: events may have been missed. */
  onReconnected(): void
  /** Gave up reconnecting by itself (the caller tries again later). */
  onClosed(): void
}

export const eventNames = [
  'BookingStatusChanged', 'BookingAssignmentChanged', 'InboxItemAdded', 'InboxItemRemoved', 'JobRequestUpdated',
  'QuoteVersionSubmitted', 'QuoteVersionStatusChanged', 'InspectionOfferSubmitted', 'ExtraWorkFlagged',
  'ReviewReceived', 'CaseUpdated', 'CaseMessageCreated', 'NotificationCreated', 'NotificationsRead', 'OtpIssued',
  'MessageCreated', 'MessagesRead', 'ChatStateChanged',
] as const

export function createHub(accessToken: () => Promise<string>, handlers: HubHandlers): Hub {
  let connection: HubConnection | null = null
  let connected = false
  return {
    start: async () => {
      const { HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr')
      connection = new HubConnectionBuilder()
        .withUrl('/hubs/realtime', { accessTokenFactory: accessToken })
        .withAutomaticReconnect([0, 2_000, 5_000, 10_000, 30_000])
        .configureLogging(LogLevel.None)
        .build()
      for (const name of eventNames) {
        connection.on(name, (payload: Record<string, unknown>) => handlers.onEvent(name, payload ?? {}))
      }
      connection.onreconnecting(() => { connected = false })
      connection.onreconnected(() => { connected = true; handlers.onReconnected() })
      connection.onclose(() => { connected = false; handlers.onClosed() })
      await connection.start()
      connected = true
    },
    stop: async () => { connected = false; await connection?.stop() },
    invoke: async (method, ...args) => { await connection?.invoke(method, ...args) },
    isConnected: () => connected,
  }
}
