import { router } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import type { Application } from '../api/applications'
import { useMe } from '../auth/useMe'
import { AppText } from '../components/AppText'
import { BrandBand } from '../components/BrandBand'
import { Button } from '../components/Button'
import { Card } from '../components/Card'
import { localDigits } from '../i18n'
import { color, radius, space } from '../theme'
import { isEditable } from './useApplication'

/** Provider home before approval (P-09 entry): how far the application is and what happens next. */
export function ApplicationHome({ app }: { app: Application }) {
  const { t, i18n } = useTranslation()
  const me = useMe()
  const firstName = me.data?.fullName?.trim().split(/\s+/)[0]
  const done = app.steps.filter((s) => s.state === 'Complete').length
  const n = (value: number) => localDigits(value, i18n.language)
  const editable = isEditable(app.status)
  return (
    <>
      <BrandBand>
        <AppText variant="caption" tone="onPrimary">{t('work.kicker').toUpperCase()}</AppText>
        <AppText variant="display" tone="onPrimary">{firstName ? t('home.greeting', { name: firstName }) : t('work.title')}</AppText>
        <AppText tone="onPrimary">{t(`apply.home.${app.status}`)}</AppText>
      </BrandBand>
      <ApplicationCard app={app} done={done} editable={editable} n={n} />
    </>
  )
}

/** The application's progress and the one button that moves it on. */
export function ApplicationCard({ app, done, editable, n }: {
  app: Application; done: number; editable: boolean; n: (value: number) => string
}) {
  const { t } = useTranslation()
  return (
    <Card style={{ gap: space[3] }} testID="application-card">
      <AppText variant="h2">{t('apply.home.title')}</AppText>
      {editable && (
        <>
          <AppText>{t('apply.home.progress', { done: n(done), total: n(app.steps.length) })}</AppText>
          <View style={styles.meter}><View style={[styles.fill, { width: `${(done / Math.max(app.steps.length, 1)) * 100}%` }]} /></View>
        </>
      )}
      <Button label={t(editable ? (done === app.steps.length ? 'apply.home.review' : 'apply.home.continue') : 'apply.home.seeStatus')}
        onPress={() => router.push('/apply/review')} testID="open-application" />
    </Card>
  )
}

const styles = StyleSheet.create({
  meter: { height: 10, borderRadius: radius.full, backgroundColor: color.border, overflow: 'hidden' },
  fill: { height: 10, borderRadius: radius.full, backgroundColor: color.success },
})
