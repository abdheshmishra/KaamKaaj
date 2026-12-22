import { api, newIdempotencyKey } from './client'
import { clientApp } from './config'

/** This phone's push address on the server (FR-NOT-002, step 7.6). */
export const devicesApi = {
  register: (token: string, platform: 'android' | 'ios' | 'web') =>
    api<{ registered: boolean; lastSeenAtUtc: string }>('/me/device-tokens', {
      method: 'PUT', body: { token, platform, app: clientApp },
    }),
  disable: (token: string) =>
    api<void>('/me/device-tokens/disable', { method: 'POST', body: { token }, idempotencyKey: newIdempotencyKey() }),
}
