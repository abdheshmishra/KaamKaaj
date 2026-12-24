import { router } from 'expo-router'
import Constants from 'expo-constants'
import { useTranslation } from 'react-i18next'
import { variant } from '../api/config'
import { useSession } from '../api/session'
import { useMe, useSignOut } from '../auth/useMe'
import { openHelp } from '../lib/help'
import { formatPhone } from '../lib/phone'
import { AppText } from './AppText'
import { Button } from './Button'
import { Card } from './Card'
import { LanguageSwitch } from './LanguageSwitch'
import { PushSetting } from './PushPrompt'
import { RoleSwitch } from './RoleSwitch'
import { Screen } from './Screen'
import { SignInCard } from './SignInCard'
import { ErrorState, LoadingState } from './States'

/**
 * Account tab of both apps (C-28 / P account): who is signed in, language, sign out. Customer app: addresses, reviews
 * and cases. Provider app: reviews received, team (company admins), cases and switching between provider roles.
 */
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
            <Button variant="link" label={t('account.editProfile')} onPress={() => router.push('/account/profile')} testID="edit-profile" />
            <Button variant="link" label={t('notifications.title')} onPress={() => router.push('/notifications')} testID="notifications-link" />
            {variant === 'customer' && (
              <>
                <Button variant="link" label={t('account.menu.addresses')} onPress={() => router.push('/account/addresses')} testID="addresses" />
                <Button variant="link" label={t('account.menu.reviews')} onPress={() => router.push('/account/reviews')} testID="my-reviews" />
                <Button variant="link" label={t('account.menu.cases')} onPress={() => router.push('/cases')} testID="my-cases" />
              </>
            )}
            {variant === 'provider' && (
              <>
                {me.data.activeRole !== 'CompanyMember' && (
                  <>
                    <Button variant="link" label={t('nav.earnings')} onPress={() => router.push('/work/earnings')} testID="earnings-link" />
                    <Button variant="link" label={t('payouts.title')} onPress={() => router.push('/work/payouts')} testID="payouts-link" />
                  </>
                )}
                <Button variant="link" label={t('account.menu.reviewsReceived')} onPress={() => router.push('/work/reviews')} testID="reviews-received" />
                {me.data.activeRole === 'CompanyAdmin' && (
                  <Button variant="link" label={t('company.team.open')} onPress={() => router.push('/work/team')} testID="team-link" />
                )}
                <Button variant="link" label={t('account.menu.cases')} onPress={() => router.push('/cases')} testID="my-cases" />
                <RoleSwitch roles={me.data.roles.map((r) => r.role)} active={me.data.activeRole} />
              </>
            )}
          </Card>
        )}
      <Card>
        <AppText variant="h2">{t('language.label')}</AppText>
        <LanguageSwitch />
      </Card>
      {state.status === 'signedIn' ? <PushSetting /> : null}
      <Button variant="link" label={t('legal.title')} onPress={() => openHelp()} testID="help-link" />
      {state.status === 'signedIn' && (
        <Button label={t('account.signOut')} variant="secondary" testID="sign-out"
          onPress={() => void signOut().then(() => router.replace('/welcome'))} />
      )}
      <AppText variant="caption" tone="muted">{t('app.name')} {Constants.expoConfig?.version}</AppText>
    </Screen>
  )
}
