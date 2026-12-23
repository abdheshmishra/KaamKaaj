import { Linking, Platform } from 'react-native'

export interface Pin {
  latitude: number
  longitude: number
}

/** Rough box around Nepal, the same as the server's (D-102). */
export const inNepal = (pin: Pin) =>
  pin.latitude >= 26.3 && pin.latitude <= 30.5 && pin.longitude >= 80 && pin.longitude <= 88.3

/** Six decimals (about 10 cm), as the database keeps them. */
export const roundPin = (pin: Pin): Pin => ({
  latitude: Math.round(pin.latitude * 1e6) / 1e6,
  longitude: Math.round(pin.longitude * 1e6) / 1e6,
})

/** The phone's own maps app (D-095): Android's map chooser, Apple Maps on iPhone. No map library or key in the app. */
export function mapsUrl({ latitude, longitude }: Pin) {
  const at = `${latitude},${longitude}`
  return Platform.OS === 'ios' ? `https://maps.apple.com/?ll=${at}&q=${at}` : `geo:${at}?q=${at}`
}

/** Opens the pin in maps; a phone without a maps app gets the maps website instead. */
export async function openInMaps(pin: Pin) {
  try {
    await Linking.openURL(mapsUrl(pin))
  } catch {
    await Linking.openURL(`https://www.google.com/maps/search/?api=1&query=${pin.latitude},${pin.longitude}`)
  }
}
