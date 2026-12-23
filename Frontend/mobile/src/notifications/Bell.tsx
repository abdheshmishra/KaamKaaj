import { useQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { Bell as BellIcon } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { variant } from '../api/config'
import { notificationsApi, notificationsKey } from '../api/notifications'
import { useSession } from '../api/session'
import { AppText } from '../components/AppText'
import { localDigits } from '../i18n'
import { color, radius, touchTarget } from '../theme'

/** The bell on the home band with the unread count (C-02 → C-27). Signed in only; live updates refresh it. */
export function Bell() {
  const { t, i18n } = useTranslation()
  const signedIn = useSession().status === 'signedIn'
  const count = useQuery({
    queryKey: notificationsKey.count(variant),
    queryFn: () => notificationsApi.page(variant, null, 1),
    enabled: signedIn,
    select: (page) => page.unreadCount,
    refetchInterval: 120_000, // fallback while live updates are down
  })
  if (!signedIn) return null
  const unread = count.data ?? 0
  return (
    <Pressable accessibilityRole="button" testID="bell" onPress={() => router.push('/notifications')}
      accessibilityLabel={unread > 0 ? t('notifications.bellUnread', { count: unread }) : t('notifications.title')}
      style={({ pressed }) => [styles.bell, pressed && styles.pressed]}>
      <BellIcon color={color.onPrimary} size={24} />
      {unread > 0 && (
        <View style={styles.badge} testID="bell-badge">
          <AppText variant="caption" style={styles.badgeText}>{localDigits(unread > 9 ? '9+' : String(unread), i18n.language)}</AppText>
        </View>
      )}
    </Pressable>
  )
}

const styles = StyleSheet.create({
  bell: { width: touchTarget, height: touchTarget, borderRadius: radius.full, alignItems: 'center', justifyContent: 'center',
    backgroundColor: 'rgba(255,255,255,0.16)' },
  pressed: { backgroundColor: 'rgba(255,255,255,0.28)' },
  badge: { position: 'absolute', top: 2, right: 0, minWidth: 20, height: 20, paddingHorizontal: 5, borderRadius: 10,
    backgroundColor: color.accent, alignItems: 'center', justifyContent: 'center', borderWidth: 2, borderColor: color.primary },
  badgeText: { color: '#1f1300', fontWeight: '700', lineHeight: 14 },
})
