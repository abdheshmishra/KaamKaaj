import { StyleSheet, TextInput, View, type TextInputProps } from 'react-native'
import { useTranslation } from 'react-i18next'
import { color, fontFamily, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'

export interface TextFieldProps extends Omit<TextInputProps, 'style'> {
  label: string
  error?: string
  helper?: string
  prefix?: string
  /** A shorter multi-line box (about two lines), for message boxes kept on screen. */
  compact?: boolean
}

/** A labelled text input with helper or error text (design system §3, §5.1). The error is read out with the field. */
export function TextField({ label, error, helper, prefix, compact, ...input }: TextFieldProps) {
  const { i18n } = useTranslation()
  return (
    <View style={styles.field}>
      <AppText variant="small" style={styles.label}>{label}</AppText>
      <View style={[styles.box, error ? styles.boxError : null]}>
        {prefix && <AppText tone="muted" style={styles.prefix}>{prefix}</AppText>}
        <TextInput accessibilityLabel={label} accessibilityHint={error ?? helper} placeholderTextColor={color.textMuted}
          maxFontSizeMultiplier={1.3}
          style={[styles.input, input.multiline && (compact ? styles.multilineCompact : styles.multiline), { fontFamily: i18n.language === 'ne' ? fontFamily.neRegular : fontFamily.regular }]}
          {...input} />
      </View>
      {error ? <AppText variant="small" tone="danger" accessibilityLiveRegion="polite">{error}</AppText>
        : helper ? <AppText variant="small" tone="muted">{helper}</AppText> : null}
    </View>
  )
}

const styles = StyleSheet.create({
  field: { gap: space[1] },
  label: { fontWeight: '600', color: color.text },
  box: { flexDirection: 'row', alignItems: 'center', minHeight: touchTarget + 4, borderWidth: 1,
    borderColor: color.borderStrong, borderRadius: radius.sm, backgroundColor: color.surface, paddingHorizontal: space[3] },
  boxError: { borderColor: color.danger, borderWidth: 2 },
  prefix: { marginRight: space[2] },
  multiline: { minHeight: 110, textAlignVertical: 'top' },
  multilineCompact: { minHeight: 56, maxHeight: 120, textAlignVertical: 'top' },
  input: { flex: 1, minWidth: 0, fontSize: 16, color: color.text, paddingVertical: space[2] },
})
