import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import type { PublicProfile } from '../api/catalog'
import { rateText } from '../catalog/price'
import { localDigits } from '../i18n'
import { formatMonthYear, formatNumber } from '../lib/format'
import { color, space } from '../theme'
import { AppText } from './AppText'
import { Button } from './Button'
import { Card } from './Card'
import { Avatar, Badges, Rating } from './ProviderBits'

/**
 * What customers see of a provider (C-07): photo, name, labels with what was checked, rating, jobs, about, services
 * and rates, areas served. Never phone, full name or address (FR-WRK-011). `children` goes between the about text and
 * the services (the customer app puts the next free times there).
 */
export function PublicProfileView({ p, children }: { p: PublicProfile; children?: React.ReactNode }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [allAreas, setAllAreas] = useState(false)
  const areas = allAreas ? p.areas : p.areas.slice(0, 5)
  return (
    <>
      <View style={styles.top}>
        <Avatar name={p.displayName} photo={p.photo} size={72} />
        <View style={{ flex: 1, gap: 2 }}>
          <AppText variant="h1">{p.displayName}</AppText>
          <AppText variant="small" tone="muted">
            {t(`providers.${p.type === 'Company' ? 'company' : 'individual'}`)}
            {p.memberSince ? ` · ${t('provider.memberSince', { date: formatMonthYear(p.memberSince, lang) })}` : ''}
          </AppText>
        </View>
      </View>
      {!p.isBookable && <AppText tone="warning">{t('provider.notTakingBookings')}</AppText>}
      <View style={styles.meta}>
        <Rating average={p.ratingAverage} count={p.ratingCount} isNew={p.isNew} />
        <AppText variant="small" tone="muted">{t('provider.jobs', { count: p.completedJobCount, n: formatNumber(p.completedJobCount, lang) })}</AppText>
      </View>
      <Badges explain badges={p.badges} />
      {p.bio ? <AppText>{p.bio}</AppText> : null}

      {children}

      <Card>
        <AppText variant="h2">{t('provider.services')}</AppText>
        {p.services.length === 0 ? <AppText tone="muted">{t('provider.noServices')}</AppText> : p.services.map((s) => (
          <View key={s.serviceId} style={styles.row}>
            <View style={{ flex: 1 }}>
              <AppText>{s.name}</AppText>
              <AppText variant="small" tone="muted">{s.categoryName}</AppText>
            </View>
            <View style={{ alignItems: 'flex-end' }}>
              <AppText variant="bodyStrong" tone="primary">
                {s.rate === null ? t('price.byQuote') : rateText(t, s.rate, s.priceBasis, s.unitName, lang)}
              </AppText>
              {s.priceBasis === 'PerHour' && s.minHours ? (
                <AppText variant="small" tone="muted">{t('provider.minHours', { n: formatNumber(s.minHours, lang) })}</AppText>
              ) : null}
            </View>
          </View>
        ))}
      </Card>

      <Card>
        <AppText variant="h2">{t('provider.areas')}</AppText>
        {areas.map((a) => (
          <View key={a.municipalityId} style={styles.row}>
            <AppText style={{ flex: 1 }}>{a.municipalityName}</AppText>
            <AppText variant="small" tone="muted">{t('provider.wards', { list: a.wardNos.map((w) => localDigits(w, lang)).join(', ') })}</AppText>
          </View>
        ))}
        {p.areas.length > 5 && !allAreas && <Button variant="secondary" label={t('provider.showAll')} onPress={() => setAllAreas(true)} />}
      </Card>
    </>
  )
}

const styles = StyleSheet.create({
  top: { flexDirection: 'row', alignItems: 'center', gap: space[3] },
  meta: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: space[3] },
  row: { flexDirection: 'row', gap: space[3], paddingVertical: space[2], borderTopWidth: 1, borderTopColor: color.border },
})
