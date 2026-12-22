import * as Notifications from 'expo-notifications'
import { router } from 'expo-router'
import { useEffect } from 'react'
import { Linking, Platform } from 'react-native'
import { devicesApi } from '../api/devices'
import { easProjectId } from '../api/config'
import { session } from '../api/session'
import { storage } from './storage'
import { hrefFromLink } from './links'

/**
 * Push notifications on the phone (D-086 step 7.6). The person is asked only after an explanation (after a first
 * booking, or on the worker's home), and the app works the same when they say no. When allowed, the phone's Expo push
 * address is registered with the API after every sign-in and app start; if the permission is later taken away in the
 * phone's settings, the address is turned off on the server. Signing out turns it off on the server too.
 */
export type PushStatus = 'unsupported' | 'undetermined' | 'granted' | 'denied'

const tokenKey = 'wm.pushToken'
const dismissedKey = 'wm.pushPromptDismissed'

/** Phones only, and only once the app belongs to an Expo project (the push addresses need it). */
export const pushSupported = () => (Platform.OS === 'android' || Platform.OS === 'ios') && !!easProjectId

export async function getPushStatus(): Promise<PushStatus> {
  if (!pushSupported()) return 'unsupported'
  const permission = await Notifications.getPermissionsAsync()
  if (permission.granted) return 'granted'
  return permission.canAskAgain ? 'undetermined' : 'denied'
}

/** "Turn on": asks the phone (once), then registers. Returns what the person chose. */
export async function turnOnPush(): Promise<PushStatus> {
  if (!pushSupported()) return 'unsupported'
  const asked = await Notifications.requestPermissionsAsync()
  if (!asked.granted) return asked.canAskAgain ? 'undetermined' : 'denied'
  await registerThisPhone()
  return 'granted'
}

/** Brings the server in line with the phone: register when allowed, turn off when the permission was taken away. */
export async function syncPush(): Promise<void> {
  if (!pushSupported() || session.get().status !== 'signedIn') return
  try {
    const permission = await Notifications.getPermissionsAsync()
    if (permission.granted) {
      await registerThisPhone()
      return
    }
    const saved = await storage.get(tokenKey)
    if (saved) {
      await devicesApi.disable(saved).catch(() => undefined)
      await storage.remove(tokenKey)
    }
  } catch {
    // Push is a convenience: never let it break the app.
  }
}

async function registerThisPhone() {
  if (Platform.OS === 'android') {
    await Notifications.setNotificationChannelAsync('default', {
      name: 'Bookings and jobs',
      importance: Notifications.AndroidImportance.HIGH,
    })
  }
  const { data: token } = await Notifications.getExpoPushTokenAsync({ projectId: easProjectId! })
  await devicesApi.register(token, Platform.OS === 'ios' ? 'ios' : 'android')
  await storage.set(tokenKey, token)
}

/** The explanation card was closed with "Not now": don't show it again on this phone (Account can still turn on). */
export const pushPrompt = {
  dismissed: async () => (await storage.get(dismissedKey)) === '1',
  dismiss: () => storage.set(dismissedKey, '1'),
}

/** The phone's own settings page for this app (after "Don't allow", only the person can turn it back on there). */
export const openPhoneSettings = () => void Linking.openSettings()

/**
 * Root of the app: show messages that arrive while the app is open, register after sign-in, re-check when the app
 * comes back to the front, and open the right screen when a notification is tapped (also when the tap started the app).
 */
export function usePush() {
  useEffect(() => {
    if (!pushSupported()) return
    Notifications.setNotificationHandler({
      handleNotification: async () =>
        ({ shouldShowBanner: true, shouldShowList: true, shouldPlaySound: true, shouldSetBadge: false }),
    })
    const open = (response: Notifications.NotificationResponse | null) => {
      const url = response?.notification.request.content.data?.url
      const href = typeof url === 'string' ? hrefFromLink(url) : null
      if (href) router.push(href as never)
    }
    open(Notifications.getLastNotificationResponse())
    const taps = Notifications.addNotificationResponseReceivedListener(open)
    let wasSignedIn = session.get().status === 'signedIn'
    if (wasSignedIn) void syncPush()
    const stop = session.subscribe(() => {
      const signedIn = session.get().status === 'signedIn'
      if (signedIn && !wasSignedIn) void syncPush()
      wasSignedIn = signedIn
    })
    return () => { taps.remove(); stop() }
  }, [])
}
