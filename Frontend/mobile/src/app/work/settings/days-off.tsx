import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { providerSettingsApi, type DaysOffScope } from '../../../api/providerSettings'
import { useMe } from '../../../auth/useMe'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { Card } from '../../../components/Card'
import { Screen } from '../../../components/Screen'
import { SelectField } from '../../../components/SelectField'
import { EmptyState, ErrorState, LoadingState } from '../../../components/States'
import { TextField } from '../../../components/TextField'
import { localDigits } from '../../../i18n'
import { errorText } from '../../../lib/errorText'
import { addDays, formatDay, formatNumber, nepalToday } from '../../../lib/format'
import { useOnline } from '../../../lib/useOnline'
import { color, space } from '../../../theme'
import { settingsKey } from '../../../work/queryKeys'

/** Longest single entry the API takes (D-050). */
const maxDays = 30

/**
 * Days off (P-07, after approval): your own days off, or for a company admin the company's closed days. Pick the first
 * day and how many days (up to 30), from today on (Nepal date). Bookings already on those days are not cancelled: the
 * screen says how many there are so the provider can deal with them.
 */
export default function DaysOff() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const me = useMe()
  const company = me.data?.activeRole === 'CompanyAdmin'
  const scope: DaysOffScope = company ? 'Company' : 'Self'
  const today = nepalToday()
  const queryClient = useQueryClient()
  const list = useQuery({
    queryKey: settingsKey.daysOff(scope), enabled: !!me.data,
    queryFn: () => providerSettingsApi.daysOff(scope, today, addDays(today, 365)),
  })
  const [from, setFrom] = useState('')
  const [count, setCount] = useState('1')
  const [note, setNote] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const days = useMemo(() => Array.from({ length: 180 }, (_, i) => addDays(today, i)), [today])
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: settingsKey.daysOff(scope) })
    void queryClient.invalidateQueries({ queryKey: settingsKey.profile })
  }
  const add = useMutation({
    mutationFn: providerSettingsApi.addDaysOff,
    onSuccess: () => { setFrom(''); setCount('1'); setNote(''); refresh() },
  })
  const remove = useMutation({ mutationFn: providerSettingsApi.removeDayOff, onSuccess: refresh })

  function submit() {
    if (!from) { setProblem(t('settings.daysOff.pickStart')); return }
    setProblem(null)
    add.mutate({ scope, fromDate: from, toDate: addDays(from, Number(count) - 1), note: note.trim() || null })
  }

  return (
    <Screen back title={t(company ? 'settings.daysOff.titleCompany' : 'settings.daysOff.title')}
      onRefresh={() => void list.refetch()} refreshing={list.isRefetching}>
      <AppText tone="muted">{t(company ? 'settings.daysOff.introCompany' : 'settings.daysOff.intro')}</AppText>

      <Card style={{ gap: space[3] }}>
        <AppText variant="h2">{t('settings.daysOff.addTitle')}</AppText>
        {problem && <Banner tone="danger">{problem}</Banner>}
        {add.isError && <Banner tone="danger">{errorText(t, add.error)}</Banner>}
        {add.isSuccess && (
          <Banner tone={add.data.overlappingBookingCount > 0 ? 'warning' : 'success'}>
            {add.data.overlappingBookingCount > 0
              ? t('settings.daysOff.overlap', { count: add.data.overlappingBookingCount, n: formatNumber(add.data.overlappingBookingCount, lang) })
              : t('settings.daysOff.added')}
          </Banner>
        )}
        <SelectField label={t('settings.daysOff.from')} value={from || undefined} testID="off-from"
          options={days.map((d) => ({ value: d, label: formatDay(d, lang) }))} onChange={setFrom} />
        <SelectField label={t('mobile.howManyDays')} value={count} testID="off-count"
          options={Array.from({ length: maxDays }, (_, i) => ({ value: String(i + 1), label: t('mobile.daysCount', { count: i + 1, n: localDigits(i + 1, lang) }) }))}
          onChange={setCount} />
        {from !== '' && Number(count) > 1 && (
          <AppText variant="small" tone="muted">{t('mobile.lastDayOff', { day: formatDay(addDays(from, Number(count) - 1), lang) })}</AppText>
        )}
        <TextField label={t('settings.daysOff.note')} maxLength={200} value={note} onChangeText={setNote} testID="off-note" />
        <Button label={t('settings.daysOff.add')} disabled={!online} busy={add.isPending} onPress={submit} testID="off-add" />
      </Card>

      <AppText variant="h2">{t('settings.daysOff.upcoming')}</AppText>
      {remove.isError && <Banner tone="danger">{errorText(t, remove.error)}</Banner>}
      {list.isError ? <ErrorState error={list.error} onRetry={() => void list.refetch()} />
        : !list.data ? <LoadingState />
          : list.data.items.length === 0 ? <EmptyState message={t('settings.daysOff.none')} /> : (
            <Card style={{ gap: 0, paddingVertical: space[1] }}>
              {list.data.items.map((d, i) => (
                <View key={d.dayOffId} style={[styles.row, i > 0 && styles.line]}>
                  <View style={{ flex: 1 }}>
                    <AppText variant="bodyStrong">{formatDay(d.localDate, lang)}</AppText>
                    {d.note ? <AppText variant="small" tone="muted">{d.note}</AppText> : null}
                  </View>
                  <Button variant="link" label={t('photos.remove')} disabled={!online || remove.isPending}
                    onPress={() => remove.mutate(d.dayOffId)} testID={`off-remove-${d.localDate}`} />
                </View>
              ))}
            </Card>
          )}
    </Screen>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: space[2], paddingVertical: space[1] },
  line: { borderTopWidth: 1, borderTopColor: color.border },
})
