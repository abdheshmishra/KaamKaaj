import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { stepsFor, type Application, type StepBodies, type StepName, type Versioned } from '../api/applications'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { Screen } from '../components/Screen'
import { localDigits } from '../i18n'
import { useOnline } from '../lib/useOnline'
import { color, radius, space } from '../theme'
import { stepErrorText } from './stepHelpers'
import { isEditable, type SaveStep } from './useApplication'

/**
 * Frame of one sign-up step (P-02…P-07, CO-01, CO-02): "Step n of N" with a progress bar, the reviewer's reason when
 * changes were asked for, a read-only notice while under review, and Save and continue / Save draft at the bottom.
 * `build` returns the body to save, or null when the form found a problem itself.
 */
export function StepFrame<S extends StepName>({ versioned, step, save, title, intro, build, children }: {
  versioned: Versioned<Application>
  step: S
  save: SaveStep<S>
  title: string
  intro?: string
  build: () => StepBodies[S] | null
  children: ReactNode
}) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const app = versioned.data
  const steps = stepsFor(app.type)
  const index = steps.indexOf(step)
  const editable = isEditable(app.status)
  const state = app.steps.find((s) => s.step === step)?.state
  const saved = save.isSuccess && save.variables?.next === false
  const n = (value: number) => localDigits(value, i18n.language)

  function submit(next: boolean) {
    const body = build()
    if (body) save.mutate({ body, next })
  }

  return (
    <Screen back footer={editable ? (
      <View style={{ gap: space[2] }}>
        {!online && <AppText variant="small" tone="muted">{t('apply.needsInternet')}</AppText>}
        <Button label={index === steps.length - 1 ? t('apply.saveAndReview') : t('apply.saveAndContinue')}
          disabled={!online} busy={save.isPending && save.variables?.next === true} onPress={() => submit(true)} testID="save-next" />
        <Button variant="secondary" label={t('apply.saveDraft')} disabled={!online || save.isPending}
          busy={save.isPending && save.variables?.next === false} onPress={() => submit(false)} testID="save-draft" />
      </View>
    ) : undefined}>
      <View style={{ gap: space[2] }}>
        <AppText variant="small" tone="muted">{t('apply.stepOf', { n: n(index + 1), total: n(steps.length) })}</AppText>
        <View style={styles.meter} accessibilityElementsHidden importantForAccessibility="no-hide-descendants">
          <View style={[styles.fill, { width: `${((index + 1) / steps.length) * 100}%` }]} />
        </View>
      </View>
      <AppText variant="h1">{title}</AppText>
      {intro && <AppText tone="muted">{intro}</AppText>}
      {state === 'ChangesRequested' && <ChangesBanner app={app} />}
      {!editable && <Banner tone="info">{t('apply.locked')}</Banner>}
      {saved && <Banner tone="success">{t('apply.savedDraft')}</Banner>}
      {save.isError && <Banner tone="danger">{stepErrorText(t, save.error)}</Banner>}
      <View pointerEvents={editable ? 'auto' : 'none'} style={[{ gap: space[4] }, !editable && styles.locked]}>{children}</View>
    </Screen>
  )
}

/** The reviewer's reason for asking for changes; the reviewer is never named (P-09). */
export function ChangesBanner({ app }: { app: Application }) {
  const { t } = useTranslation()
  const reason = app.decision?.reason
  const label = typeof reason === 'string' ? reason : reason?.label
  return <Banner tone="warning">{[t('apply.changesTitle'), label, app.decision?.note].filter(Boolean).join('\n')}</Banner>
}

const styles = StyleSheet.create({
  meter: { height: 8, borderRadius: radius.full, backgroundColor: color.border, overflow: 'hidden' },
  fill: { height: 8, borderRadius: radius.full, backgroundColor: color.primary },
  locked: { opacity: 0.75 },
})
