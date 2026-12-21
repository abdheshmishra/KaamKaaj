import { Text, type TextProps } from 'react-native'
import { useTranslation } from 'react-i18next'
import { color, font, fontFamily, type FontVariant } from '../theme'

type Weight = 'regular' | 'medium' | 'semibold' | 'bold'

/** The family for a weight; Nepali uses Noto Sans Devanagari (no medium face: semibold stands in). */
function family(weight: Weight, nepali: boolean) {
  if (!nepali) return fontFamily[weight]
  return weight === 'bold' ? fontFamily.neBold : weight === 'regular' ? fontFamily.neRegular : fontFamily.neSemibold
}

export interface AppTextProps extends TextProps {
  variant?: FontVariant
  tone?: 'default' | 'muted' | 'primary' | 'danger' | 'success' | 'warning' | 'onPrimary'
}

const tones = {
  default: color.text, muted: color.textMuted, primary: color.primary, danger: color.danger,
  success: color.success, warning: color.warning, onPrimary: color.onPrimary,
} as const

/**
 * All text in the app: the type scale from the design system (§2.2), the right font for the language, and +2 px line
 * height for Devanagari. Titles are marked as headings for screen readers. Follows the phone's font size up to 1.3×.
 */
export function AppText({ variant = 'body', tone = 'default', style, ...rest }: AppTextProps) {
  const { i18n } = useTranslation()
  const nepali = i18n.language === 'ne'
  const f = font[variant]
  const heading = variant === 'display' || variant === 'h1' || variant === 'h2'
  return (
    <Text
      accessibilityRole={heading ? 'header' : undefined}
      maxFontSizeMultiplier={1.3}
      style={[{ fontFamily: family(f.weight, nepali), fontSize: f.fontSize, lineHeight: f.lineHeight + (nepali ? 2 : 0),
        color: tones[tone] }, style]}
      {...rest}
    />
  )
}
