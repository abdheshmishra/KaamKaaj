import { Tabs } from 'expo-router'
import { CalendarCheck, House, MessageCircle, UserRound } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { tabScreenOptions } from '../../components/TabBar'
import { TabLabel } from '../../components/TabLabel'

/** The customer app's tabs: Home · Bookings · Messages · Account (design system §5.6). */
export default function CustomerTabs() {
  const { t, i18n } = useTranslation()
  return (
    <Tabs screenOptions={tabScreenOptions(i18n.language)}>
      <Tabs.Screen name="index" options={{ title: t('nav.home'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.home" color={color} />, tabBarIcon: ({ color }) => <House color={color} size={24} /> }} />
      <Tabs.Screen name="bookings" options={{ title: t('nav.bookings'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.bookings" color={color} />, tabBarIcon: ({ color }) => <CalendarCheck color={color} size={24} /> }} />
      <Tabs.Screen name="messages" options={{ title: t('nav.messages'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.messages" color={color} />, tabBarIcon: ({ color }) => <MessageCircle color={color} size={24} /> }} />
      <Tabs.Screen name="account" options={{ title: t('nav.account'), tabBarLabel: ({ color }) => <TabLabel textKey="nav.account" color={color} />, tabBarIcon: ({ color }) => <UserRound color={color} size={24} /> }} />
    </Tabs>
  )
}
