import { useQueryClient } from '@tanstack/react-query'
import { Pressable, StyleSheet, View } from 'react-native'
import { useTranslation } from 'react-i18next'
import { accountApi } from '../api/account'
import { profileKey } from '../api/queryKeys'
import { session } from '../api/session'
import { meKey } from '../auth/useMe'
import { languages } from '../i18n'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'

/**
 * English / नेपाली choice (FR-LOC-001); remembered on this phone and, when signed in, saved on the profile, because
 * notifications, texts and messages are written in the profile's language (FR-NOT-004, step 8.4). Saving is best
 * effort: the screen language changes either way.
 */
export function LanguageSwitch() {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const choose = async (language: string) => {
    await i18n.changeLanguage(language)
    if (session.get().status !== 'signedIn') return
    try {
      const { data, etag } = await accountApi.profile()
      if (data.preferredLanguage === language) return
      await accountApi.saveProfile({ fullName: data.fullName ?? '', email: data.email ?? null, preferredLanguage: language }, etag)
      void queryClient.invalidateQueries({ queryKey: profileKey })
      void queryClient.invalidateQueries({ queryKey: meKey })
    } catch {
      // Offline or refused: the phone keeps the choice; the profile page can save it later.
    }
  }
  return (
    <View accessibilityRole="radiogroup" accessibilityLabel={t('language.label')} style={styles.row}>
      {languages.map((language) => {
        const selected = i18n.language === language
        return (
          <Pressable key={language} accessibilityRole="radio" accessibilityState={{ selected }}
            onPress={() => void choose(language)} style={[styles.option, selected && styles.selected]}>
            <AppText variant="bodyStrong" tone={selected ? 'primary' : 'default'}>{t(`language.${language}`)}</AppText>
          </Pressable>
        )
      })}
    </View>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', gap: space[2] },
  option: { flex: 1, minHeight: touchTarget, borderRadius: radius.md, borderWidth: 1, borderColor: color.borderStrong,
    backgroundColor: color.surface, alignItems: 'center', justifyContent: 'center' },
  selected: { borderColor: color.primary, borderWidth: 2, backgroundColor: color.primarySubtle },
})
