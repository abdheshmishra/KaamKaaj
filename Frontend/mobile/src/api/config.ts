import Constants from 'expo-constants'
import { Platform } from 'react-native'

/** Which store app this build is (D-086): set by APP_VARIANT at build time, see app.config.ts. */
export const variant: 'customer' | 'provider' =
  Constants.expoConfig?.extra?.variant === 'provider' ? 'provider' : 'customer'

/** The app name the API records for the session (`UserSessions.App`). */
export const clientApp = variant === 'provider' ? 'ProviderApp' : 'CustomerApp'

/**
 * The API address. Set EXPO_PUBLIC_API_URL in .env.local (a phone on Wi-Fi needs the PC's network address).
 * Without it: the Android emulator reaches the PC as 10.0.2.2; the browser view and iOS simulator use localhost.
 */
const fallback = Platform.OS === 'android' ? 'http://10.0.2.2:5080' : 'http://localhost:5080'
export const apiBase = `${(process.env.EXPO_PUBLIC_API_URL || fallback).replace(/\/$/, '')}/api/v1`

/** The website, for the few things the app links to there (provider agreement, PDFs). Set EXPO_PUBLIC_WEB_URL. */
export const webBase = (process.env.EXPO_PUBLIC_WEB_URL || 'http://localhost:5173').replace(/\/$/, '')

/**
 * The Expo project the push addresses belong to (step 7.6). It comes from the owner's Expo account: set
 * EAS_PROJECT_ID when building (app.config.ts puts it in `extra.eas.projectId`). Without it the app can't get a push
 * address, so it doesn't offer notifications at all.
 */
export const easProjectId: string | null =
  (Constants.expoConfig?.extra?.eas as { projectId?: string } | undefined)?.projectId || null
