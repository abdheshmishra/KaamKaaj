import * as SecureStore from 'expo-secure-store'
import { Platform } from 'react-native'

/**
 * Small values kept on the phone. On Android and iOS they go to the system's secure storage (Keystore / Keychain,
 * D-086) — the refresh token must never be in plain storage. The browser view used during development has no secure
 * storage, so there the values live in memory only (signing in again after a reload).
 */
const memory = new Map<string, string>()
const native = Platform.OS === 'android' || Platform.OS === 'ios'
const options: SecureStore.SecureStoreOptions = { keychainAccessible: SecureStore.AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY }

export const storage = {
  get: async (key: string): Promise<string | null> => (native ? SecureStore.getItemAsync(key, options) : memory.get(key) ?? null),
  set: async (key: string, value: string): Promise<void> => {
    if (native) await SecureStore.setItemAsync(key, value, options)
    else memory.set(key, value)
  },
  remove: async (key: string): Promise<void> => {
    if (native) await SecureStore.deleteItemAsync(key, options)
    else memory.delete(key)
  },
}
