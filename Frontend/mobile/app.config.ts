import type { ConfigContext, ExpoConfig } from 'expo/config'

/**
 * One code base, two store apps (D-019, D-086). APP_VARIANT picks which one is built:
 * - customer (default): book services; signs in as CustomerApp.
 * - provider: workers, company admins and members; signs in as ProviderApp.
 * Names, app ids and icons are working values until the brand is decided (OD-01).
 */
const variant = process.env.APP_VARIANT === 'provider' ? 'provider' : 'customer'

const apps = {
  customer: { name: 'Worker Marketplace', id: 'np.workermarketplace.customer', scheme: 'workermarketplace' },
  provider: { name: 'WM Provider', id: 'np.workermarketplace.provider', scheme: 'workermarketplace-provider' },
} as const

export default ({ config }: ConfigContext): ExpoConfig => ({
  ...config,
  name: apps[variant].name,
  slug: `worker-marketplace-${variant}`,
  version: '0.1.0',
  orientation: 'portrait',
  icon: './assets/icon.png',
  scheme: apps[variant].scheme,
  userInterfaceStyle: 'light',
  ios: { supportsTablet: true, bundleIdentifier: apps[variant].id },
  android: {
    package: apps[variant].id,
    adaptiveIcon: {
      backgroundColor: '#3448C5',
      foregroundImage: './assets/android-icon-foreground.png',
      backgroundImage: './assets/android-icon-background.png',
      monochromeImage: './assets/android-icon-monochrome.png',
    },
    predictiveBackGestureEnabled: false,
    // Permissions the apps never use, which libraries add by default (step 7.8): fingerprint (secure storage works
    // without it) and drawing over other apps (only the development menu needs that).
    blockedPermissions: [
      'android.permission.USE_BIOMETRIC',
      'android.permission.USE_FINGERPRINT',
      'android.permission.SYSTEM_ALERT_WINDOW',
    ],
  },
  web: { favicon: './assets/favicon.png', bundler: 'metro' },
  plugins: [
    'expo-router',
    ['expo-splash-screen', { image: './assets/splash-icon.png', imageWidth: 160, backgroundColor: '#3448C5' }],
    'expo-secure-store',
    // Photos only: no microphone. The texts are what iPhone shows when it asks (Android uses its own wording).
    [
      'expo-image-picker',
      {
        microphonePermission: false,
        cameraPermission: 'Take photos of the job to show the problem or the finished work.',
        photosPermission: 'Choose photos of the job to show the problem or the finished work.',
      },
    ],
    'expo-font',
    ['expo-notifications', { color: '#3448C5' }],
    // Location only while the app is open, only when "Use my current location" is tapped (D-095, D-102).
    [
      'expo-location',
      {
        locationWhenInUsePermission: 'Put a pin on your address so the worker can find you.',
        isIosBackgroundLocationEnabled: false,
        isAndroidBackgroundLocationEnabled: false,
      },
    ],
  ],
  experiments: { typedRoutes: true },
  // The Expo project for push (the owner's Expo account, D-086); absent until it exists.
  extra: { variant, ...(process.env.EAS_PROJECT_ID ? { eas: { projectId: process.env.EAS_PROJECT_ID } } : {}) },
})
