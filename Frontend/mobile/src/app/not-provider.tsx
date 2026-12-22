import { router } from 'expo-router'
import * as Linking from 'expo-linking'
import { useTranslation } from 'react-i18next'
import { useMe, useSignOut } from '../auth/useMe'
import { AppText } from '../components/AppText'
import { Button } from '../components/Button'
import { RoleSwitch } from '../components/RoleSwitch'
import { Screen } from '../components/Screen'

/**
 * The provider app, signed in by someone whose active role isn't a provider role. If they have one, they continue as
 * it here; applying in the app comes in step 7.5, until then the website does it (D-086).
 */
export default function NotProvider() {
  const { t } = useTranslation()
  const signOut = useSignOut()
  const me = useMe()
  return (
    <Screen title={t('roles.workWithUs')}>
      {me.data && <RoleSwitch roles={me.data.roles.map((r) => r.role)} active={me.data.activeRole} />}
      <AppText>{t('work.empty.notApproved')}</AppText>
      <AppText tone="muted">{t('mobile.comingSoon')}</AppText>
      <Button label={t('mobile.useWebsite')} variant="secondary"
        onPress={() => void Linking.openURL(process.env.EXPO_PUBLIC_WEB_URL || 'http://localhost:5173/work-with-us')} />
      <Button variant="link" label={t('account.signOut')} onPress={() => void signOut().then(() => router.replace('/welcome'))} />
    </Screen>
  )
}
