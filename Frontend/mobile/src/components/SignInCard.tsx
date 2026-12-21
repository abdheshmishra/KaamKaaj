import { router } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { AppText } from './AppText'
import { Button } from './Button'
import { Card } from './Card'

/** Shown on customer tabs that need a sign-in while browsing signed out. */
export function SignInCard({ message }: { message: string }) {
  const { t } = useTranslation()
  return (
    <Card>
      <AppText>{message}</AppText>
      <Button label={t('welcome.signIn')} onPress={() => router.push('/sign-in')} />
    </Card>
  )
}
