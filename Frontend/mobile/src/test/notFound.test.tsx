import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen } from 'expo-router/testing-library'
import type { ReactNode } from 'react'
import { Text } from 'react-native'
import NotFound from '../app/+not-found'

// Step 7.7: on the emulator, a link to a screen the app doesn't have showed Expo Router's developer page.
let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}
beforeEach(() => { queryClient = new QueryClient() })
afterEach(() => queryClient.clear())

test('an unknown link shows a plain message and a way home', async () => {
  await renderRouter({ index: () => <Text>Home screen</Text>, '+not-found': NotFound }, { initialUrl: '/no-such-screen', wrapper })
  expect(await screen.findByText("We couldn't find this")).toBeTruthy()
  expect(screen.queryByText(/Unmatched Route/)).toBeNull()
  await fireEvent.press(screen.getByTestId('go-home'))
  expect(await screen.findByText('Home screen')).toBeTruthy()
})
