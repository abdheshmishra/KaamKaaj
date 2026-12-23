import { Redirect, Tabs } from 'expo-router'
import { BriefcaseBusiness, House, IdCard, MessageCircle, UserRound } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { useSession } from '../../api/session'
import { tabScreenOptions } from '../../components/TabBar'
import { TabLabel } from '../../components/TabLabel'

/** The provider app's tabs: Home · Jobs · Messages · Profile · Account (D-076 menu). Every page needs a sign-in. */
export default function ProviderTabs() {
  const { t, i18n } = useTranslation()
  const state = useSession()
  if (state.status === 'signedOut') return <Redirect href="/welcome" />
  return (
    <Tabs screenOptions={tabScreenOptions(i18n.language)}>
      <Tabs.Screen name="index" options={{ title: t('nav.workHome'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.workHome" color={color} />, tabBarIcon: ({ color }) => <House color={color} size={24} /> }} />
      <Tabs.Screen name="jobs" options={{ title: t('nav.jobs'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.jobs" color={color} />, tabBarIcon: ({ color }) => <BriefcaseBusiness color={color} size={24} /> }} />
      <Tabs.Screen name="messages" options={{ title: t('nav.messages'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.messages" color={color} />, tabBarIcon: ({ color }) => <MessageCircle color={color} size={24} /> }} />
      <Tabs.Screen name="profile" options={{ title: t('nav.profile'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.profile" color={color} />, tabBarIcon: ({ color }) => <IdCard color={color} size={24} /> }} />
      <Tabs.Screen name="account" options={{ title: t('nav.account'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.account" color={color} />, tabBarIcon: ({ color }) => <UserRound color={color} size={24} /> }} />
    </Tabs>
  )
}
