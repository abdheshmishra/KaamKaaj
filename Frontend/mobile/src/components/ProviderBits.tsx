import { Image, StyleSheet, View } from 'react-native'
import { useTranslation } from 'react-i18next'
import type { BadgeType, FileLink } from '../api/catalog'
import { formatNumber } from '../lib/format'
import { color, radius, space, tint } from '../theme'
import { AppText } from './AppText'

/** Provider photo, or the first letter on a soft tint. */
export function Avatar({ name, photo, size = 52 }: { name: string; photo: FileLink | string | null; size?: number }) {
  const uri = typeof photo === 'string' ? photo : photo?.url
  const style = { width: size, height: size, borderRadius: size / 2 }
  if (uri) return <Image source={{ uri }} style={style} accessibilityIgnoresInvertColors />
  return (
    <View style={[style, styles.letter]} accessibilityElementsHidden importantForAccessibility="no-hide-descendants">
      <AppText variant="h2" style={{ color: tint[0].fg }}>{name.charAt(0)}</AppText>
    </View>
  )
}

/** Verification labels; with `explain`, each says what was checked (FR-TRS-001, D-013). */
export function Badges({ badges, explain = false }: { badges: { badge: BadgeType; categoryName?: string | null }[]; explain?: boolean }) {
  const { t } = useTranslation()
  const shown = badges.filter((b) => b.badge !== 'PhoneVerified')
  if (shown.length === 0) return null
  return (
    <View style={explain ? styles.explained : styles.row} accessibilityLabel={t('provider.labels')}>
      {shown.map((b, i) => (
        <View key={`${b.badge}-${i}`} style={explain ? styles.explainItem : undefined}>
          <View style={styles.badge}>
            <AppText variant="caption" tone="success">✓ {t(`badge.${b.badge}.name`)}{b.categoryName ? ` — ${b.categoryName}` : ''}</AppText>
          </View>
          {explain && <AppText variant="small" tone="muted">{t(`badge.${b.badge}.what`)}</AppText>}
        </View>
      ))}
    </View>
  )
}

/** "★ 4.6 · 23 reviews", or "New" while there are fewer than 3 reviews (D-022). */
export function Rating({ average, count, isNew }: { average: number | null; count: number; isNew: boolean }) {
  const { t, i18n } = useTranslation()
  if (isNew || average === null) {
    return <View style={styles.newTag}><AppText variant="caption" style={{ color: tint[2].fg }}>{t('provider.new')}</AppText></View>
  }
  return (
    <AppText variant="small" accessibilityLabel={t('provider.ratingLabel', { rating: average.toFixed(1), count })}>
      <AppText variant="small" style={{ color: color.accent }}>★</AppText> {formatNumber(average, i18n.language)} · {t('provider.reviews', { count, n: formatNumber(count, i18n.language) })}
    </AppText>
  )
}

const styles = StyleSheet.create({
  letter: { backgroundColor: tint[0].bg, alignItems: 'center', justifyContent: 'center' },
  row: { flexDirection: 'row', flexWrap: 'wrap', gap: space[1] },
  explained: { gap: space[2] },
  explainItem: { gap: 2 },
  badge: { alignSelf: 'flex-start', backgroundColor: color.successSubtle, borderRadius: radius.full, paddingHorizontal: space[2], paddingVertical: 2 },
  newTag: { alignSelf: 'flex-start', backgroundColor: tint[2].bg, borderRadius: radius.full, paddingHorizontal: space[2], paddingVertical: 2 },
})
