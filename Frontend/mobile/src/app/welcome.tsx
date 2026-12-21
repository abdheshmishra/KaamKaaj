import { Redirect, router } from 'expo-router'
import { StyleSheet, View } from 'react-native'
import { useTranslation } from 'react-i18next'
import { variant } from '../api/config'
import { useSession } from '../api/session'
import { AppText } from '../components/AppText'
import { BrandBand } from '../components/BrandBand'
import { Button } from '../components/Button'
import { Card } from '../components/Card'
import { LanguageSwitch } from '../components/LanguageSwitch'
import { Screen } from '../components/Screen'
import { space } from '../theme'

/** C-01 Welcome and language. The customer app can be browsed without signing in; the provider app can't. */
export default function Welcome() {
  const { t } = useTranslation()
  const state = useSession()
  if (state.status === 'signedIn') return <Redirect href="/" />
  return (
    <Screen>
      <BrandBand>
        <AppText variant="caption" tone="onPrimary">{variant === 'provider' ? t('mobile.providerApp').toUpperCase() : ''}</AppText>
        <AppText variant="display" tone="onPrimary">{t('app.name')}</AppText>
        <AppText tone="onPrimary">{variant === 'provider' ? t('roles.about.IndividualWorker') : t('home.intro')}</AppText>
      </BrandBand>
      <Card>
        <AppText variant="h2">{t('language.label')}</AppText>
        <LanguageSwitch />
      </Card>
      {variant === 'customer' && (
        <View style={styles.trust}>
          {(['trust1', 'trust2', 'trust3'] as const).map((key) => (
            <AppText key={key}>✓ {t(`welcome.${key}`)}</AppText>
          ))}
        </View>
      )}
      <Button label={t('welcome.signIn')} onPress={() => router.push('/sign-in')} />
      {variant === 'customer' && (
        <Button label={t('welcome.browse')} variant="secondary" onPress={() => router.replace('/(customer)')} />
      )}
    </Screen>
  )
}

const styles = StyleSheet.create({ trust: { gap: space[2] } })
