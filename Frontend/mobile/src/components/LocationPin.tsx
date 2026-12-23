import * as Location from 'expo-location'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Linking, StyleSheet, View } from 'react-native'
import { inNepal, openInMaps, roundPin, type Pin } from '../lib/maps'
import { color, radius, space } from '../theme'
import { AppText } from './AppText'
import { Button } from './Button'

type State = 'idle' | 'asking' | 'denied' | 'blocked' | 'failed' | 'abroad'

/**
 * Optional map pin on the address screen (C-11, D-095, D-102). The text says why first; the phone asks for the
 * location only when "Use my current location" is tapped, and only while the app is open (no background location).
 */
export function LocationPin({ value, onChange, error }: {
  value: Pin | null
  onChange: (pin: Pin | null) => void
  error?: string
}) {
  const { t } = useTranslation()
  const [state, setState] = useState<State>('idle')

  async function locateMe() {
    setState('asking')
    try {
      const permission = await Location.requestForegroundPermissionsAsync()
      if (permission.status !== Location.PermissionStatus.GRANTED) {
        setState(permission.canAskAgain ? 'denied' : 'blocked')
        return
      }
      // No extra Google "Location Accuracy" prompt: declining it made the request fail even with GPS working (D-102).
      const position = await Location.getCurrentPositionAsync({ accuracy: Location.Accuracy.High, mayShowUserSettingsDialog: false })
      const pin = roundPin({ latitude: position.coords.latitude, longitude: position.coords.longitude })
      if (!inNepal(pin)) {
        setState('abroad')
        return
      }
      setState('idle')
      onChange(pin)
    } catch {
      setState('failed')
    }
  }

  const message = state === 'denied' ? t('maps.appDenied')
    : state === 'blocked' ? t('maps.appBlocked')
      : state === 'failed' ? t('maps.appFailed')
        : state === 'abroad' ? t('maps.abroad')
          : undefined

  return (
    <View style={styles.box} testID="location-pin">
      <AppText variant="bodyStrong">{t('maps.title')}</AppText>
      <View style={styles.status}>
        <View style={[styles.dot, value && styles.dotSet]} />
        <AppText variant="bodyStrong" accessibilityLiveRegion="polite">{value ? t('maps.pinSet') : t('maps.noPin')}</AppText>
      </View>
      <AppText variant="small" tone="muted">{t('maps.appWhy')}</AppText>
      {message && <AppText variant="small" tone="danger" accessibilityLiveRegion="polite">{message}</AppText>}
      {error && <AppText variant="small" tone="danger">{error}</AppText>}
      <Button variant="secondary" label={state === 'asking' ? t('maps.locating') : value ? t('maps.useLocationAgain') : t('maps.useLocation')}
        busy={state === 'asking'} disabled={state === 'asking'} onPress={() => void locateMe()} testID="use-location" />
      {state === 'blocked' && (
        <Button variant="link" label={t('maps.openSettings')} onPress={() => void Linking.openSettings()} testID="open-settings" />
      )}
      {value && (
        <View style={styles.row}>
          <Button variant="link" label={t('maps.check')} onPress={() => void openInMaps(value)} testID="check-pin" />
          <Button variant="link" label={t('maps.remove')} onPress={() => onChange(null)} testID="remove-pin" />
        </View>
      )}
    </View>
  )
}

const styles = StyleSheet.create({
  box: {
    gap: space[2], padding: space[4], borderRadius: radius.md, borderWidth: 1, borderColor: color.border,
    backgroundColor: color.surface,
  },
  status: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  dot: { width: 10, height: 10, borderRadius: 5, backgroundColor: color.borderStrong },
  dotSet: { backgroundColor: color.accent },
  row: { flexDirection: 'row', flexWrap: 'wrap', gap: space[4] },
})
