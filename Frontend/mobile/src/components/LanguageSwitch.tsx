import { Pressable, StyleSheet, View } from 'react-native'
import { useTranslation } from 'react-i18next'
import { languages } from '../i18n'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'

/** English / नेपाली choice (FR-LOC-001); remembered on this phone. */
export function LanguageSwitch() {
  const { t, i18n } = useTranslation()
  return (
    <View accessibilityRole="radiogroup" accessibilityLabel={t('language.label')} style={styles.row}>
      {languages.map((language) => {
        const selected = i18n.language === language
        return (
          <Pressable key={language} accessibilityRole="radio" accessibilityState={{ selected }}
            onPress={() => void i18n.changeLanguage(language)} style={[styles.option, selected && styles.selected]}>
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
