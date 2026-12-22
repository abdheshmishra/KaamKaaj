import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Screen } from '../../components/Screen'
import { useOnline } from '../../lib/useOnline'
import { space } from '../../theme'
import { settingsErrorText } from './settingsErrorText'

/**
 * Frame of one provider settings screen: back, title, intro, a saved / error message and one Save button at the
 * bottom. `onSave` runs the screen's own checks and starts the save.
 */
export function SettingsFrame({ title, intro, save, onSave, children }: {
  title: string
  intro?: string
  save: { isPending: boolean; isSuccess: boolean; isError: boolean; error: unknown }
  onSave: () => void
  children: ReactNode
}) {
  const { t } = useTranslation()
  const online = useOnline()
  return (
    <Screen back title={title} footer={(
      <View style={{ gap: space[1] }}>
        {!online && <AppText variant="small" tone="muted">{t('apply.needsInternet')}</AppText>}
        <Button label={t('settings.save')} disabled={!online} busy={save.isPending} onPress={onSave} testID="settings-save" />
      </View>
    )}>
      {intro && <AppText tone="muted">{intro}</AppText>}
      {save.isSuccess && <Banner tone="success">{t('settings.saved')}</Banner>}
      {save.isError && <Banner tone="danger">{settingsErrorText(t, save.error)}</Banner>}
      {children}
    </Screen>
  )
}
