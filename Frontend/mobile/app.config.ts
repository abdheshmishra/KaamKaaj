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

/**
 * Store builds (step 11.6, D-129): WM_RELEASE=1 checks that the app talks to the real https API and website (the
 * addresses are built into the app and can't be changed afterwards). WM_VERSION_CODE is the Android version number;
 * every upload to the store needs a higher one.
 */
function checkReleaseAddresses() {
  if (process.env.WM_RELEASE !== '1') return
  for (const name of ['EXPO_PUBLIC_API_URL', 'EXPO_PUBLIC_WEB_URL']) {
    const value = process.env[name] ?? ''
    let url: URL | undefined
    try {
      url = new URL(value)
    } catch {
      url = undefined
    }
    const local = !url || ['localhost', '127.0.0.1', '10.0.2.2'].includes(url.hostname) || /^192\.168\./.test(url.hostname)
    if (!url || url.protocol !== 'https:' || local) {
      throw new Error(`Release build: ${name} must be the public https address (now "${value}").`)
    }
  }
  if (!/^[1-9]\d*$/.test(process.env.WM_VERSION_CODE ?? '')) {
    throw new Error('Release build: set WM_VERSION_CODE (a whole number, higher than the last store upload).')
  }
}

checkReleaseAddresses()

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
    versionCode: Number(process.env.WM_VERSION_CODE ?? 1),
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
    './plugins/with-release-signing.js',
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
