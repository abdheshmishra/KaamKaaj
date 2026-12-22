import { router } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { AppText } from '../components/AppText'
import { Button } from '../components/Button'
import { Screen } from '../components/Screen'

/**
 * A link to a screen the app doesn't have (an old or mistyped link, step 7.7). Without this, Expo Router shows its
 * developer page; people get a plain message and a way home instead.
 */
export default function NotFound() {
  const { t } = useTranslation()
  return (
    <Screen>
      <AppText variant="h1" testID="not-found">{t('state.notFoundTitle')}</AppText>
      <Button label={t('state.goHome')} onPress={() => router.replace('/')} testID="go-home" />
    </Screen>
  )
}
