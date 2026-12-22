import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { isProviderRole, type RoleId } from '../api/account'
import { useSwitchRole } from '../auth/useSwitchRole'
import { errorText } from '../lib/errorText'
import { useOnline } from '../lib/useOnline'
import { space } from '../theme'
import { AppText } from './AppText'
import { Banner } from './Banner'
import { Button } from './Button'

/** "Continue as …" for each provider role this person has besides the active one (the provider app's roles only). */
export function RoleSwitch({ roles, active }: { roles: RoleId[]; active: RoleId }) {
  const { t } = useTranslation()
  const online = useOnline()
  const switchRole = useSwitchRole()
  const others = roles.filter((r) => r !== active && isProviderRole(r))
  if (others.length === 0) return null
  return (
    <View style={{ gap: space[2] }}>
      <AppText variant="bodyStrong">{t('roles.title')}</AppText>
      {switchRole.isError && <Banner tone="danger">{errorText(t, switchRole.error)}</Banner>}
      {others.map((role) => (
        <View key={role} style={{ gap: 2 }}>
          <Button variant="secondary" label={t('roles.continueAs', { role: t(`roles.name.${role}`) })} disabled={!online}
            busy={switchRole.isPending && switchRole.variables?.role === role} onPress={() => switchRole.mutate({ role })} testID={`role-${role}`} />
          <AppText variant="small" tone="muted">{t(`roles.about.${role}`)}</AppText>
        </View>
      ))}
    </View>
  )
}
