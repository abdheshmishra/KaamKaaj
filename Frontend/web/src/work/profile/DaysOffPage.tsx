import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { providerSettingsApi, type DaysOffScope } from '../../api/providerSettings'
import styles from '../../apply/Apply.module.css'
import { useMe } from '../../auth/useMe'
import { Button } from '../../components/Button'
import { Banner, TextField } from '../../components/Form'
import { errorText } from '../../components/errorText'
import { formStyles } from '../../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatDay } from '../../format/dates'
import { addDays, formatNumber, nepalToday } from '../../format/format'
import { settingsKey } from '../queryKeys'

/** Longest single entry the API takes (D-050). */
const maxDays = 30

/**
 * Days off (P-07, after approval): your own days off, or for a company admin the company's closed days. Up to 30 days
 * at a time, from today on (Nepal date). Existing bookings on those days are not cancelled: the page says how many
 * there are so the provider can deal with them.
 */
export function DaysOffPage() {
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
  const [to, setTo] = useState('')
  const [note, setNote] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: settingsKey.daysOff(scope) })
    void queryClient.invalidateQueries({ queryKey: settingsKey.profile })
  }
  const add = useMutation({
    mutationFn: providerSettingsApi.addDaysOff,
    onSuccess: () => { setFrom(''); setTo(''); setNote(''); refresh() },
  })
  const remove = useMutation({ mutationFn: providerSettingsApi.removeDayOff, onSuccess: refresh })

  function submit(event: { preventDefault: () => void }) {
    event.preventDefault()
    const end = to || from
    if (!from) { setProblem(t('settings.daysOff.pickStart')); return }
    if (from < today) { setProblem(t('errors.field.DATE_IN_PAST')); return }
    if (end < from) { setProblem(t('errors.field.END_BEFORE_START')); return }
    if (end > addDays(from, maxDays - 1)) { setProblem(t('settings.daysOff.tooLong', { n: formatNumber(maxDays, lang) })); return }
    setProblem(null)
    add.mutate({ scope, fromDate: from, toDate: end, note: note.trim() || null })
  }

  const title = t(company ? 'settings.daysOff.titleCompany' : 'settings.daysOff.title')
  return (
    <>
      <p className={styles.progress}><Link to="/work/profile">{t('settings.back')}</Link></p>
      <h1>{title}</h1>
      <p className={styles.intro}>{t(company ? 'settings.daysOff.introCompany' : 'settings.daysOff.intro')}</p>

      <form className={`${formStyles.form} ${styles.section}`} noValidate onSubmit={submit} style={{ maxWidth: 'none' }}>
        <h2>{t('settings.daysOff.addTitle')}</h2>
        {problem && <Banner tone="danger">{problem}</Banner>}
        {add.isError && <Banner tone="danger">{errorText(t, add.error)}</Banner>}
        {add.isSuccess && (
          <Banner tone={add.data.overlappingBookingCount > 0 ? 'warning' : 'success'}>
            {add.data.overlappingBookingCount > 0
              ? t('settings.daysOff.overlap', { count: add.data.overlappingBookingCount, n: formatNumber(add.data.overlappingBookingCount, lang) })
              : t('settings.daysOff.added')}
          </Banner>
        )}
        <div className={styles.row2}>
          <TextField label={t('settings.daysOff.from')} type="date" min={today} value={from} onChange={(e) => setFrom(e.target.value)} />
          <TextField label={t('settings.daysOff.to')} helper={t('settings.daysOff.toHelp')} type="date" min={from || today}
            value={to} onChange={(e) => setTo(e.target.value)} />
        </div>
        <TextField label={t('settings.daysOff.note')} maxLength={200} value={note} onChange={(e) => setNote(e.target.value)} />
        <div className={formStyles.actions}>
          <Button type="submit" disabled={!online || add.isPending}>{add.isPending ? t('common.saving') : t('settings.daysOff.add')}</Button>
        </div>
      </form>

      <section aria-labelledby="days-off-list" className={styles.section}>
        <h2 id="days-off-list">{t('settings.daysOff.upcoming')}</h2>
        {remove.isError && <Banner tone="danger">{errorText(t, remove.error)}</Banner>}
        {list.isError ? <ErrorState error={list.error} onRetry={() => void list.refetch()} />
          : !list.data ? <LoadingState />
            : list.data.items.length === 0 ? <EmptyState message={t('settings.daysOff.none')} /> : (
              <ul className={styles.history}>
                {list.data.items.map((d) => (
                  <li key={d.dayOffId} className={styles.dayOff}>
                    <span><strong>{formatDay(d.localDate, lang)}</strong>{d.note && <span className={styles.muted}> · {d.note}</span>}</span>
                    <button type="button" className={formStyles.linkButton} disabled={!online || remove.isPending}
                      aria-label={t('settings.daysOff.removeNamed', { day: formatDay(d.localDate, lang) })}
                      onClick={() => remove.mutate(d.dayOffId)}>{t('photos.remove')}</button>
                  </li>
                ))}
              </ul>
            )}
      </section>
    </>
  )
}
