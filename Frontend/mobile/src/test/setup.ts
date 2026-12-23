// Shared test set-up: the phone's secure storage in memory, connection status, and the app's languages.
import '../i18n'

const mockVault = new Map<string, string>()
jest.mock('expo-secure-store', () => ({
  AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY: 'afterFirstUnlockThisDevice',
  getItemAsync: jest.fn(async (key: string) => mockVault.get(key) ?? null),
  setItemAsync: jest.fn(async (key: string, value: string) => { mockVault.set(key, value) }),
  deleteItemAsync: jest.fn(async (key: string) => { mockVault.delete(key) }),
}))
jest.mock('@react-native-community/netinfo', () => require('@react-native-community/netinfo/jest/netinfo-mock.js'))

export const secureVault = mockVault

// Stack screens from react-native-screens report themselves hidden while they mount in tests; query them anyway.
// eslint-disable-next-line @typescript-eslint/no-require-imports
require('@testing-library/react-native').configure({ defaultIncludeHiddenElements: true })

// No real live-update connection in tests: a fake the tests can drive (fakeHub.emit, step 8.4).
jest.mock('../realtime/hub', () => ({
  ...jest.requireActual('../realtime/hub'),
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  createHub: require('./fakeHub').createFakeHub,
}))
afterEach(() => {
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  require('../realtime/live').resetLive()
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  require('./fakeHub').fakeHub.reset()
})
