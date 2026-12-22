import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Bell } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { getPushStatus, openPhoneSettings, pushPrompt, turnOnPush } from '../lib/push'
import { color, radius, space } from '../theme'
import { AppText } from './AppText'
import { Button } from './Button'
import { Card } from './Card'

const pushKey = ['push-status'] as const

/** Whether notifications are on for this phone, and whether the explanation card was closed. Re-read on app focus. */
function usePushState() {
  return useQuery({
    queryKey: pushKey,
    queryFn: async () => ({ status: await getPushStatus(), dismissed: await pushPrompt.dismissed() }),
    networkMode: 'always',
    staleTime: 0,
  })
}

function useTurnOn() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: turnOnPush,
    networkMode: 'always',
    onSettled: () => client.invalidateQueries({ queryKey: pushKey }),
  })
}

/**
 * The explanation before the phone's own question (D-086: notifications are asked for after a first booking or on the
 * worker's home, explained first). Shown only while the phone hasn't been asked; "Not now" hides it on this phone.
 */
export function PushPrompt({ reason }: { reason: string }) {
  const { t } = useTranslation()
  const client = useQueryClient()
  const state = usePushState()
  const turnOn = useTurnOn()
  if (state.data?.status !== 'undetermined' || state.data.dismissed) return null
  const notNow = () => void pushPrompt.dismiss().then(() => client.invalidateQueries({ queryKey: pushKey }))
  return (
    <Card testID="push-prompt">
      <View style={{ flexDirection: 'row', gap: space[3], alignItems: 'center' }}>
        <View style={{ backgroundColor: color.primarySubtle, borderRadius: radius.full, padding: space[2] }}>
          <Bell color={color.primary} size={22} />
        </View>
        <AppText variant="bodyStrong" style={{ flex: 1 }}>{t('mobile.push.title')}</AppText>
      </View>
      <AppText>{reason}</AppText>
      <AppText variant="small" tone="muted">{t('mobile.push.later')}</AppText>
      <Button label={t('mobile.push.turnOn')} busy={turnOn.isPending} onPress={() => turnOn.mutate()} testID="push-turn-on" />
      <Button variant="link" label={t('mobile.push.notNow')} onPress={notNow} testID="push-not-now" />
    </Card>
  )
}

/** Account tab: notifications on, off (with the way to turn them on) or not available. */
export function PushSetting() {
  const { t } = useTranslation()
  const state = usePushState()
  const turnOn = useTurnOn()
  const status = state.data?.status
  if (!status || status === 'unsupported') return null
  return (
    <Card testID="push-setting">
      <AppText variant="h2">{t('mobile.push.setting')}</AppText>
      {status === 'granted' ? <AppText testID="push-on">{t('mobile.push.on')}</AppText>
        : status === 'denied' ? (
          <>
            <AppText>{t('mobile.push.blocked')}</AppText>
            <Button variant="secondary" label={t('mobile.push.openSettings')} onPress={openPhoneSettings} testID="push-settings" />
          </>
        ) : (
          <>
            <AppText>{t('mobile.push.off')}</AppText>
            <Button variant="secondary" label={t('mobile.push.turnOn')} busy={turnOn.isPending}
              onPress={() => turnOn.mutate()} testID="push-turn-on" />
          </>
        )}
    </Card>
  )
}
