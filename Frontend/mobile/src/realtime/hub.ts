import type { HubConnection } from '@microsoft/signalr'
import { apiBase } from '../api/config'

/**
 * The thin layer over Microsoft's SignalR client (D-095), so tests can swap in a fake (src/test/fakeHub.ts).
 * The hub sits next to the API: `{API address}/hubs/realtime`.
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

export const hubUrl = `${apiBase.replace(/\/api\/v1$/, '')}/hubs/realtime`

export function createHub(accessToken: () => Promise<string>, handlers: HubHandlers): Hub {
  let connection: HubConnection | null = null
  let connected = false
  return {
    start: async () => {
      const { HubConnectionBuilder, HttpTransportType, LogLevel } = await import('@microsoft/signalr')
      connection = new HubConnectionBuilder()
        .withUrl(hubUrl, { accessTokenFactory: accessToken, transport: HttpTransportType.WebSockets })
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
