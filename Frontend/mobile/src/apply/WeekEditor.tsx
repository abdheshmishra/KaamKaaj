import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import type { DayHours } from '../api/applications'
import { AppText } from '../components/AppText'
import { Button } from '../components/Button'
import { Card } from '../components/Card'
import { Checkbox } from '../components/Checkbox'
import { SelectField } from '../components/SelectField'
import { localDigits } from '../i18n'
import { space } from '../theme'
import { dayName, halfHours } from './week'

/** Weekly hours (P-07): each day on or off, up to four times a day, and "copy to all working days". */
export function WeekEditor({ week, onChange }: { week: DayHours[]; onChange: (next: DayHours[]) => void }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const name = (d: number) => dayName(d, lang)
  const update = (d: number, ranges: DayHours['ranges']) => onChange(week.map((x) => (x.dayOfWeek === d ? { ...x, ranges } : x)))
  const first = week.find((d) => d.ranges.length > 0)
  const times = halfHours.map((time) => ({ value: time, label: localDigits(time, lang) }))

  return (
    <>
      {week.map((d) => (
        <Card key={d.dayOfWeek} style={{ gap: space[2] }}>
          <View style={styles.head}>
            <View style={{ flex: 1 }}>
              <Checkbox label={name(d.dayOfWeek)} checked={d.ranges.length > 0}
                onChange={(on) => update(d.dayOfWeek, on ? [{ start: '09:00', end: '17:00' }] : [])} />
            </View>
            {d.ranges.length === 0 && <AppText variant="small" tone="muted">{t('apply.hours.off')}</AppText>}
          </View>
          {d.ranges.map((r, i) => (
            <View key={i} style={styles.range}>
              <View style={{ flex: 1 }}>
                <SelectField label={t('apply.hours.from')} value={r.start} options={times} testID={`day-${d.dayOfWeek}-${i}-from`}
                  onChange={(v) => update(d.dayOfWeek, d.ranges.map((x, j) => (j === i ? { ...x, start: v } : x)))} />
              </View>
              <View style={{ flex: 1 }}>
                <SelectField label={t('apply.hours.to')} value={r.end} options={times.slice(1)} testID={`day-${d.dayOfWeek}-${i}-to`}
                  onChange={(v) => update(d.dayOfWeek, d.ranges.map((x, j) => (j === i ? { ...x, end: v } : x)))} />
              </View>
              <Button variant="link" label={t('photos.remove')} onPress={() => update(d.dayOfWeek, d.ranges.filter((_, j) => j !== i))} />
            </View>
          ))}
          {d.ranges.length > 0 && d.ranges.length < 4 && (
            <Button variant="link" label={t('apply.hours.addRange')}
              onPress={() => update(d.dayOfWeek, [...d.ranges, { start: '18:00', end: '20:00' }])} />
          )}
        </Card>
      ))}
      {first && (
        <Button variant="secondary" label={t('apply.hours.copy', { day: name(first.dayOfWeek) })}
          onPress={() => onChange(week.map((d) => (d.ranges.length ? { ...d, ranges: first.ranges } : d)))} />
      )}
    </>
  )
}

const styles = StyleSheet.create({
  head: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  range: { flexDirection: 'row', alignItems: 'flex-end', gap: space[2] },
})
