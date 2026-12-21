import { Tabs } from 'expo-router'
import { CalendarCheck, House, UserRound } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { tabScreenOptions } from '../../components/TabBar'

/** The customer app's tabs: Home · Bookings · Account (design system §5.6). */
export default function CustomerTabs() {
  const { t, i18n } = useTranslation()
  return (
    <Tabs screenOptions={tabScreenOptions(i18n.language)}>
      <Tabs.Screen name="index" options={{ title: t('nav.home'), tabBarIcon: ({ color }) => <House color={color} size={24} /> }} />
      <Tabs.Screen name="bookings" options={{ title: t('nav.bookings'), tabBarIcon: ({ color }) => <CalendarCheck color={color} size={24} /> }} />
      <Tabs.Screen name="account" options={{ title: t('nav.account'), tabBarIcon: ({ color }) => <UserRound color={color} size={24} /> }} />
    </Tabs>
  )
}
