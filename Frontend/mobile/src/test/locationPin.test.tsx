import { fireEvent, render, screen, waitFor } from '@testing-library/react-native'
import * as Location from 'expo-location'
import { useState } from 'react'
import { Linking, Platform } from 'react-native'
import { LocationPin } from '../components/LocationPin'
import { mapsUrl, type Pin } from '../lib/maps'

jest.mock('expo-location', () => ({
  requestForegroundPermissionsAsync: jest.fn(),
  getCurrentPositionAsync: jest.fn(),
  PermissionStatus: { GRANTED: 'granted', DENIED: 'denied' },
  Accuracy: { High: 4 },
}))
const location = Location as jest.Mocked<typeof Location>
const allow = (granted: boolean, canAskAgain = true) =>
  location.requestForegroundPermissionsAsync.mockResolvedValueOnce(
    { status: granted ? 'granted' : 'denied', granted, canAskAgain, expires: 'never' } as Location.LocationPermissionResponse)
const at = (latitude: number, longitude: number) =>
  location.getCurrentPositionAsync.mockResolvedValueOnce({ coords: { latitude, longitude } } as Location.LocationObject)

let latest: Pin | null = null
function Host({ start = null }: { start?: Pin | null }) {
  const [pin, setPin] = useState<Pin | null>(start)
  return <LocationPin value={pin} onChange={(next) => { latest = next; setPin(next) }} />
}

beforeEach(() => { jest.clearAllMocks(); latest = null })

it('says why first and asks for the location only when the button is tapped', async () => {
  await render(<Host />)
  expect(screen.getByText('No pin yet')).toBeTruthy()
  expect(screen.getByText(/The app asks for your location only when you tap the button below/)).toBeTruthy()
  expect(location.requestForegroundPermissionsAsync).not.toHaveBeenCalled()

  allow(true)
  at(27.678912345, 85.316789012)
  await fireEvent.press(screen.getByTestId('use-location'))
  expect(await screen.findByText('Pin added')).toBeTruthy()
  expect(latest).toEqual({ latitude: 27.678912, longitude: 85.316789 })
  expect(location.getCurrentPositionAsync).toHaveBeenCalledTimes(1)
})

it('refused: says the address can be saved without a pin; refused for good: offers Settings', async () => {
  const settings = jest.spyOn(Linking, 'openSettings').mockResolvedValue()
  await render(<Host />)
  allow(false, true)
  await fireEvent.press(screen.getByTestId('use-location'))
  expect(await screen.findByText('Location was not allowed. You can save the address without a pin.')).toBeTruthy()
  expect(screen.queryByTestId('open-settings')).toBeNull()
  expect(location.getCurrentPositionAsync).not.toHaveBeenCalled()

  allow(false, false)
  await fireEvent.press(screen.getByTestId('use-location'))
  await fireEvent.press(await screen.findByTestId('open-settings'))
  expect(settings).toHaveBeenCalled()
  expect(latest).toBeNull()
})

it('a location outside Nepal, or none found, is not used', async () => {
  await render(<Host />)
  allow(true)
  at(51.5072, -0.1276)
  await fireEvent.press(screen.getByTestId('use-location'))
  expect(await screen.findByText(/outside Nepal/)).toBeTruthy()

  allow(true)
  location.getCurrentPositionAsync.mockRejectedValueOnce(new Error('no fix'))
  await fireEvent.press(screen.getByTestId('use-location'))
  expect(await screen.findByText(/We couldn't find your location/)).toBeTruthy()
  expect(latest).toBeNull()
  expect(screen.getByText('No pin yet')).toBeTruthy()
})

it('a saved pin can be checked in the maps app or removed', async () => {
  const open = jest.spyOn(Linking, 'openURL').mockResolvedValue(undefined)
  await render(<Host start={{ latitude: 27.68, longitude: 85.31 }} />)
  expect(screen.getByText('Pin added')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('check-pin'))
  await waitFor(() => expect(open).toHaveBeenCalledWith(mapsUrl({ latitude: 27.68, longitude: 85.31 })))
  await fireEvent.press(screen.getByTestId('remove-pin'))
  expect(latest).toBeNull()
  expect(screen.getByText('No pin yet')).toBeTruthy()
})

it('the maps link goes to the phone’s own maps app', () => {
  const pin = { latitude: 27.68, longitude: 85.31 }
  expect(mapsUrl(pin)).toBe(Platform.OS === 'ios'
    ? 'https://maps.apple.com/?ll=27.68,85.31&q=27.68,85.31'
    : 'geo:27.68,85.31?q=27.68,85.31')
})
