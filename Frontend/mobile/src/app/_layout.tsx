import { NotoSans_400Regular, NotoSans_500Medium, NotoSans_600SemiBold, NotoSans_700Bold } from '@expo-google-fonts/noto-sans'
import { NotoSansDevanagari_400Regular, NotoSansDevanagari_600SemiBold, NotoSansDevanagari_700Bold } from '@expo-google-fonts/noto-sans-devanagari'
import NetInfo from '@react-native-community/netinfo'
import { QueryClient, QueryClientProvider, focusManager, onlineManager } from '@tanstack/react-query'
import { useFonts } from 'expo-font'
import { Stack } from 'expo-router'
import * as SplashScreen from 'expo-splash-screen'
import { StatusBar } from 'expo-status-bar'
import { useEffect, useState } from 'react'
import { AppState } from 'react-native'
import { SafeAreaProvider } from 'react-native-safe-area-context'
import { ApiError, refreshIfStale, restoreSession } from '../api/client'
import { BusyDialog } from '../components/BusyDialog'
import { loadSavedLanguage } from '../i18n'
import { usePush } from '../lib/push'
import { openLive } from '../realtime/live'
import { color } from '../theme'

void SplashScreen.preventAutoHideAsync()

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      // Don't retry what the server refused; retry network trouble twice.
      retry: (count, error) => count < 2 && (!(error instanceof ApiError) || error.isNetwork || error.status >= 500),
    },
  },
})

// React Query follows the phone's connection and the app coming to the front (instead of browser events).
onlineManager.setEventListener((setOnline) => NetInfo.addEventListener((s) => setOnline(s.isConnected !== false)))

/**
 * The app's root: fonts, language, data cache, and the sign-in. On start the session comes back from the refresh
 * token in secure storage; when the app returns to the front the token is renewed if it is about to run out.
 * Push: registers this phone after sign-in and opens the right screen when a notification is tapped (step 7.6).
 * Live updates: screens refresh by themselves while the app is open (step 8.4).
 */
export default function RootLayout() {
  const [fontsLoaded, fontError] = useFonts({
    NotoSans_400Regular, NotoSans_500Medium, NotoSans_600SemiBold, NotoSans_700Bold,
    NotoSansDevanagari_400Regular, NotoSansDevanagari_600SemiBold, NotoSansDevanagari_700Bold,
  })
  const [languageReady, setLanguageReady] = useState(false)
  usePush()

  useEffect(() => {
    void loadSavedLanguage().finally(() => setLanguageReady(true))
    void restoreSession()
    const subscription = AppState.addEventListener('change', (state) => {
      const active = state === 'active'
      focusManager.setFocused(active)
      if (active) void refreshIfStale()
    })
    const stopLive = openLive(queryClient) // live updates while signed in and in front (step 8.4)
    return () => { subscription.remove(); stopLive() }
  }, [])

  const ready = (fontsLoaded || !!fontError) && languageReady
  useEffect(() => {
    if (ready) void SplashScreen.hideAsync()
  }, [ready])
  if (!ready) return null

  return (
    <QueryClientProvider client={queryClient}>
      <SafeAreaProvider>
        <StatusBar style="dark" />
        <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: color.bg } }} />
        <BusyDialog />
      </SafeAreaProvider>
    </QueryClientProvider>
  )
}
