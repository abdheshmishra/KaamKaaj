import { useTranslation } from 'react-i18next'
import { Text, type ColorValue } from 'react-native'
import { fontFamily } from '../theme'

/**
 * A bottom-tab label that reads the language itself. The tab bar keeps the options it got first, so a plain
 * `title` stayed in the old language after switching; this label re-renders on its own when the language changes.
 */
export function TabLabel({ textKey, color }: { textKey: string; color: ColorValue }) {
  const { t, i18n } = useTranslation()
  const nepali = i18n.language === 'ne'
  return (
    <Text numberOfLines={1} style={{ color, fontSize: 12, fontFamily: nepali ? fontFamily.neSemibold : fontFamily.semibold }}>
      {t(textKey)}
    </Text>
  )
}
