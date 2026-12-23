import { api } from './client'

/** In-app notifications (API §10, steps 8.1 and 8.3). Texts come in the language chosen when they were written. */
export type NotificationSide = 'customer' | 'provider'

export interface NotificationItem {
  notificationId: string
  type: string
  side: 'Customer' | 'Provider'
  title: string
  body: string
  bookingId: string | null
  caseId: string | null
  /** The website page to open, e.g. /bookings/{id} or /work/jobs/{id}. */
  deepLink: string
  createdAtUtc: string
  readAtUtc: string | null
}

export interface NotificationPage {
  items: NotificationItem[]
  nextCursor: string | null
  unreadCount: number
}

export const notificationsKey = {
  all: ['notifications'] as const,
  count: (side: NotificationSide) => ['notifications', 'count', side] as const,
  list: (side: NotificationSide) => ['notifications', 'list', side] as const,
}

export const notificationsApi = {
  page: (side: NotificationSide, cursor: string | null, limit = 20) =>
    api<NotificationPage>(`/notifications?side=${side}&limit=${limit}${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''}`),
  markRead: (id: string) => api<void>(`/notifications/${id}/read`, { method: 'POST' }),
  markAllRead: (side: NotificationSide, upToNotificationId: string) =>
    api<{ markedCount: number }>(`/notifications/read-all?side=${side}`, { method: 'POST', body: { upToNotificationId } }),
}
