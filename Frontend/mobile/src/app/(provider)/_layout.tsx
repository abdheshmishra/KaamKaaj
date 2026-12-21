import { Redirect, Tabs } from 'expo-router'
import { BriefcaseBusiness, House, IdCard, UserRound } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { useSession } from '../../api/session'
import { tabScreenOptions } from '../../components/TabBar'

/** The provider app's tabs: Home · Jobs · Profile · Account (D-076 menu). Every page needs a sign-in. */
export default function ProviderTabs() {
  const { t, i18n } = useTranslation()
  const state = useSession()
  if (state.status === 'signedOut') return <Redirect href="/welcome" />
  return (
    <Tabs screenOptions={tabScreenOptions(i18n.language)}>
      <Tabs.Screen name="index" options={{ title: t('nav.workHome'), tabBarIcon: ({ color }) => <House color={color} size={24} /> }} />
      <Tabs.Screen name="jobs" options={{ title: t('nav.jobs'), tabBarIcon: ({ color }) => <BriefcaseBusiness color={color} size={24} /> }} />
      <Tabs.Screen name="profile" options={{ title: t('nav.profile'), tabBarIcon: ({ color }) => <IdCard color={color} size={24} /> }} />
      <Tabs.Screen name="account" options={{ title: t('nav.account'), tabBarIcon: ({ color }) => <UserRound color={color} size={24} /> }} />
    </Tabs>
  )
}
