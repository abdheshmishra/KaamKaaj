import { router } from 'expo-router'
import Constants from 'expo-constants'
import { useTranslation } from 'react-i18next'
import { useSession } from '../api/session'
import { useMe, useSignOut } from '../auth/useMe'
import { formatPhone } from '../lib/phone'
import { AppText } from './AppText'
import { Button } from './Button'
import { Card } from './Card'
import { LanguageSwitch } from './LanguageSwitch'
import { Screen } from './Screen'
import { SignInCard } from './SignInCard'
import { ErrorState, LoadingState } from './States'

/** Account tab of both apps (C-28 / P account): who is signed in, language, sign out. More comes with 7.2 and 7.4. */
export function AccountScreen() {
  const { t } = useTranslation()
  const state = useSession()
  const me = useMe()
  const signOut = useSignOut()

  return (
    <Screen title={t('account.title')} onRefresh={state.status === 'signedIn' ? () => void me.refetch() : undefined}
      refreshing={me.isRefetching}>
      {state.status !== 'signedIn' ? <SignInCard message={t('account.signedOutCard')} />
        : me.isError ? <ErrorState error={me.error} onRetry={() => void me.refetch()} />
        : !me.data ? <LoadingState />
        : (
          <Card>
            <AppText variant="h2">{me.data.fullName}</AppText>
            <AppText tone="muted">{t(`roles.name.${me.data.activeRole}`)} · {formatPhone(me.data.phone)}</AppText>
          </Card>
        )}
      <Card>
        <AppText variant="h2">{t('language.label')}</AppText>
        <LanguageSwitch />
      </Card>
      {state.status === 'signedIn' && (
        <Button label={t('account.signOut')} variant="secondary" testID="sign-out"
          onPress={() => void signOut().then(() => router.replace('/welcome'))} />
      )}
      <AppText variant="caption" tone="muted">{t('app.name')} {Constants.expoConfig?.version}</AppText>
    </Screen>
  )
}
