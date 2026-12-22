import { router, useLocalSearchParams } from 'expo-router'
import { CircleCheck } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PushPrompt } from '../../components/PushPrompt'
import { Screen } from '../../components/Screen'
import { color, space } from '../../theme'

/** After sending a booking request: what happens next. The booking's own page comes to the app in step 7.3. */
export default function SentScreen() {
  const { t } = useTranslation()
  const { number, name } = useLocalSearchParams<{ number?: string; name?: string }>()
  return (
    <Screen>
      <Card style={{ alignItems: 'center', gap: space[3], paddingVertical: space[6] }}>
        <CircleCheck color={color.success} size={56} />
        <AppText variant="h1" style={{ textAlign: 'center' }} testID="sent-title">{t('mobile.sentTitle', { name: name ?? '' })}</AppText>
        {number ? <AppText tone="muted">{t('mobile.bookingNumber', { number })}</AppText> : null}
        <AppText style={{ textAlign: 'center' }}>{t('mobile.sentNext')}</AppText>
      </Card>
      <PushPrompt reason={t('mobile.push.reasonBooking')} />
      <View style={{ gap: space[2] }}>
        <Button label={t('nav.bookings')} onPress={() => router.replace('/(customer)/bookings')} />
        <Button variant="secondary" label={t('nav.home')} onPress={() => router.replace('/(customer)')} />
      </View>
    </Screen>
  )
}
