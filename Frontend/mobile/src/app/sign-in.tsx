import { useMutation } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { accountApi } from '../api/account'
import { pendingSignIn } from '../auth/pendingSignIn'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { Screen } from '../components/Screen'
import { TextField } from '../components/TextField'
import { errorText, fieldErrorText } from '../lib/errorText'
import { openHelp } from '../lib/help'
import { normalisePhone } from '../lib/phone'
import { useOnline } from '../lib/useOnline'
import { space } from '../theme'

/** A-01 Enter phone number. */
export default function SignIn() {
  const { t } = useTranslation()
  const online = useOnline()
  const [phone, setPhone] = useState(pendingSignIn.get()?.phone ?? '')
  const [invalid, setInvalid] = useState(false)

  const send = useMutation({
    mutationFn: (digits: string) => accountApi.sendCode(digits),
    onSuccess: (sent, digits) => {
      pendingSignIn.set({ phone: digits, expiresAtUtc: sent.expiresAtUtc, resendAvailableAtUtc: sent.resendAvailableAtUtc })
      router.push('/code')
    },
  })

  function submit() {
    const digits = normalisePhone(phone)
    setInvalid(digits === null)
    if (digits) send.mutate(digits)
  }

  const fieldError = invalid ? t('signIn.phoneInvalid') : fieldErrorText(t, send.error, 'phone')

  return (
    <Screen title={t('signIn.title')}>
      <AppText>{t('signIn.intro')}</AppText>
      {send.isError && !fieldError && <Banner tone="danger">{errorText(t, send.error)}</Banner>}
      <TextField label={t('signIn.phoneLabel')} prefix="+977" keyboardType="phone-pad" autoComplete="tel"
        textContentType="telephoneNumber" placeholder="98XX-XXX-XXX" value={phone} onChangeText={setPhone}
        error={fieldError} helper={online ? undefined : t('signIn.offline')} returnKeyType="send"
        onSubmitEditing={submit} testID="phone" />
      <Button label={send.isPending ? t('common.sending') : t('signIn.sendCode')} onPress={submit}
        disabled={!online} busy={send.isPending} testID="send-code" />
      <AppText variant="small" tone="muted">{t('signIn.legal')}</AppText>
      <View style={{ flexDirection: 'row', gap: space[3] }}>
        <Button variant="link" label={t('legal.terms')} onPress={() => openHelp('terms')} testID="terms-link" />
        <Button variant="link" label={t('legal.privacy')} onPress={() => openHelp('privacy')} testID="privacy-link" />
      </View>
    </Screen>
  )
}
