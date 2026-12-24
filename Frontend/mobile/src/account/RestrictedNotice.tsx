import { router } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet } from 'react-native'
import { useMe } from '../auth/useMe'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { color, space } from '../theme'

/** A-06 banner: shown on the home screen of both apps while the account is restricted (FR-AUTH-012), as on the web. */
export function RestrictedNotice() {
  const { t } = useTranslation()
  const me = useMe()
  if (me.data?.status !== 'Restricted') return null
  return (
    <Pressable accessibilityRole="link" onPress={() => router.push('/account-status')} testID="restricted-notice" style={styles.wrap}>
      <Banner tone="warning">{t('status.restrictedBanner')}</Banner>
      <AppText variant="bodyStrong" style={styles.link}>{t('status.details')} ›</AppText>
    </Pressable>
  )
}

const styles = StyleSheet.create({
  wrap: { marginTop: space[3], gap: space[1] },
  link: { color: color.primary },
})
