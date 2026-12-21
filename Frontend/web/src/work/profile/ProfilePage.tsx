import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router'
import accountStyles from '../../account/Account.module.css'
import { providerSettingsApi, type BookabilityReason, type ProviderProfile } from '../../api/providerSettings'
import styles from '../../apply/Apply.module.css'
import { FileSlot, type SlotValue } from '../../apply/FileSlot'
import { useMe } from '../../auth/useMe'
import { Button } from '../../components/Button'
import { Banner, TextArea } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatMonthYear } from '../../format/dates'
import { formatNumber } from '../../format/format'
import { Badges, Rating } from '../../providers/ProviderBits'
import { PublicProfileView } from '../../providers/PublicProfileView'
import { settingsKey } from '../queryKeys'
import { settingsErrorText } from './settingsErrorText'
import { useSettingsSave, type SettingsSave } from './useSettingsSave'
import tabs from '../../pages/BookingsPage.module.css'

/** Where each "not bookable" reason can be fixed. */
const fixAt: Partial<Record<BookabilityReason, string>> = {
  OffDuty: '/work', NoActiveRates: '/work/profile/services', NoAreas: '/work/profile/areas', NoHours: '/work/profile/hours',
}

/**
 * P-18 My profile. "Edit": whether customers can book you and what to fix, photo and about text, labels, and the
 * settings pages (services and rates, areas, hours, days off). "Public view": exactly what customers see (C-07).
 * Team members have no public profile of their own; they get their hours and days off only (P-18 role differences).
 */
export function ProfilePage() {
  const { t } = useTranslation()
  const me = useMe()
  const [params, setParams] = useSearchParams()
  const isMember = me.data?.activeRole === 'CompanyMember'
  if (me.isError) return <ErrorState error={me.error} onRetry={() => void me.refetch()} />
  if (!me.data) return <LoadingState />
  if (isMember) return <MemberProfile />
  const view = params.get('view') === 'public' ? 'public' : 'edit'

  return (
    <>
      <h1>{t('settings.profile.title')}</h1>
      <div role="tablist" aria-label={t('settings.profile.viewLabel')} className={tabs.tabs}>
        {(['edit', 'public'] as const).map((v) => (
          <button key={v} role="tab" type="button" id={`tab-${v}`} aria-selected={view === v} aria-controls="profile-panel"
            className={tabs.tab} onClick={() => setParams(v === 'public' ? { view: 'public' } : {}, { replace: true })}>
            {t(`settings.profile.${v}`)}
          </button>
        ))}
      </div>
      <div role="tabpanel" id="profile-panel" aria-labelledby={`tab-${view}`}>
        {view === 'public' ? <PublicView /> : <EditView />}
      </div>
    </>
  )
}

function EditView() {
  const { t, i18n } = useTranslation()
  const profile = useQuery({ queryKey: settingsKey.profile, queryFn: providerSettingsApi.profile })
  const save = useSettingsSave(settingsKey.profile, providerSettingsApi.saveProfile)
  if (profile.isError) return <ErrorState error={profile.error} onRetry={() => void profile.refetch()} />
  if (!profile.data) return <LoadingState />
  const p = profile.data.data
  const company = p.type === 'Company'
  const lang = i18n.language

  return (
    <>
      <Bookability profile={p} />
      <div className={accountStyles.header}>
        {p.photo ? <img className={accountStyles.avatar} src={p.photo.url} alt="" />
          : <span className={accountStyles.avatar} aria-hidden="true">{p.displayName.charAt(0)}</span>}
        <div>
          <p className={accountStyles.name}>{p.displayName}</p>
          <p className={accountStyles.muted}>
            <Rating average={p.ratingAverage} count={p.ratingCount} isNew={p.ratingCount < 3} />
            {' · '}{t('provider.jobs', { count: p.completedJobCount, n: formatNumber(p.completedJobCount, lang) })}
            {p.memberSince && <> · {t('provider.memberSince', { date: formatMonthYear(p.memberSince, lang) })}</>}
          </p>
        </div>
      </div>
      <p className={styles.muted}>{t(company ? 'settings.profile.nameNoteCompany' : 'settings.profile.nameNote')}</p>
      {p.badges.length > 0 && <Badges explain badges={p.badges.map((b) => ({ badge: b.badge, categoryName: b.category }))} />}

      <h2>{t('settings.profile.settingsTitle')}</h2>
      <ul className={accountStyles.menu}>
        <li><Link to="/work/profile/services">{t('settings.services.title')}</Link></li>
        <li><Link to="/work/profile/areas">{t('settings.areas.title')}</Link></li>
        <li><Link to="/work/profile/hours">{t(company ? 'settings.hours.titleCompany' : 'settings.hours.title')}</Link></li>
        <li><Link to="/work/profile/days-off">{t(company ? 'settings.daysOff.titleCompany' : 'settings.daysOff.title')}</Link></li>
        <li><Link to="/work/reviews">{t('reviews.received.title')}</Link></li>
      </ul>

      <AboutForm key={profile.data.etag} versioned={profile.data} save={save} />

      {!company && (
        <>
          <h2>{t('settings.profile.identityTitle')}</h2>
          <p className={styles.muted}>{t('settings.profile.identityNote')}</p>
          <p><Link to="/help">{t('legal.title')}</Link></p>
        </>
      )}
    </>
  )
}

/** Whether customers can book you now, and a link to fix each reason they can't (FR-WRK-010, FR-CAT-009). */
function Bookability({ profile }: { profile: ProviderProfile }) {
  const { t, i18n } = useTranslation()
  const b = profile.bookability
  if (b.isBookable && b.outOfRangeServiceCount === 0) return <Banner tone="success">{t('settings.bookable.yes')}</Banner>
  return (
    <Banner tone="warning">
      <p><strong>{t(b.isBookable ? 'settings.bookable.yesBut' : 'settings.bookable.no')}</strong></p>
      <ul className={styles.reasons}>
        {b.reasons.map((r) => (
          <li key={r}>{t(`settings.bookable.reason.${r}`)}{fixAt[r] && <> <Link to={fixAt[r]}>{t('settings.bookable.fix')}</Link></>}</li>
        ))}
        {b.outOfRangeServiceCount > 0 && (
          <li>
            {t('settings.bookable.outOfRange', { count: b.outOfRangeServiceCount, n: formatNumber(b.outOfRangeServiceCount, i18n.language) })}
            {' '}<Link to="/work/profile/services">{t('settings.bookable.fix')}</Link>
          </li>
        )}
      </ul>
    </Banner>
  )
}

/** Photo and "about" text in English and Nepali (P-18 profile basics; photo rules as P-02). */
type ProfileBody = Parameters<typeof providerSettingsApi.saveProfile>[0]

function AboutForm({ versioned, save }: { versioned: { data: ProviderProfile; etag: string | null }; save: SettingsSave<ProfileBody, unknown> }) {
  const { t } = useTranslation()
  const online = useOnline()
  const p = versioned.data
  const [photo, setPhoto] = useState<SlotValue>(p.photo ? { existing: true, previewUrl: p.photo.url } : {})
  const [bioEn, setBioEn] = useState(p.bioEn ?? '')
  const [bioNe, setBioNe] = useState(p.bioNe ?? '')
  const field = (name: string) => {
    const codes = (save.error as { fieldErrors?: Record<string, string[]> } | null)?.fieldErrors?.[name]
    return codes?.length ? t(`errors.field.${codes[0]}`, { defaultValue: t('errors.field.INVALID_VALUE') }) : undefined
  }

  function submit(event: { preventDefault: () => void }) {
    event.preventDefault()
    save.mutate({
      etag: versioned.etag,
      body: {
        photoUploadId: photo.uploadId ?? null, removePhoto: !photo.uploadId && !photo.existing && !!p.photo,
        bioEn: bioEn.trim() || null, bioNe: bioNe.trim() || null,
      },
    })
  }

  return (
    <form className={formStyles.form} noValidate onSubmit={submit} style={{ maxWidth: 'none' }}>
      <h2>{t('settings.profile.aboutTitle')}</h2>
      {save.isSuccess && <Banner tone="success">{t('settings.saved')}</Banner>}
      {save.isError && <Banner tone="danger">{settingsErrorText(t, save.error)}</Banner>}
      <FileSlot label={t('apply.personal.photo')} helper={t('apply.personal.photoHelpIndividual')} purpose="ProfilePhoto"
        camera="user" value={photo} onChange={setPhoto} error={field('photoUploadId')} />
      <TextArea label={t('settings.profile.bioEn')} helper={t('settings.profile.bioHelp')} maxLength={500} rows={4}
        value={bioEn} onChange={(e) => setBioEn(e.target.value)} error={field('bioEn')} />
      <TextArea label={t('settings.profile.bioNe')} maxLength={500} rows={4} lang="ne"
        value={bioNe} onChange={(e) => setBioNe(e.target.value)} error={field('bioNe')} />
      <div className={formStyles.actions}>
        <Button type="submit" disabled={!online || save.isPending}>{save.isPending ? t('common.saving') : t('settings.save')}</Button>
        {(photo.existing || photo.uploadId) && (
          <Button variant="secondary" onClick={() => setPhoto({})}>{t('settings.profile.removePhoto')}</Button>
        )}
      </div>
    </form>
  )
}

function PublicView() {
  const { t } = useTranslation()
  const preview = useQuery({ queryKey: settingsKey.preview, queryFn: providerSettingsApi.preview })
  if (preview.isError) return <ErrorState error={preview.error} onRetry={() => void preview.refetch()} />
  if (!preview.data) return <LoadingState />
  return (
    <>
      <Banner tone="info">{t('settings.profile.publicNote')}</Banner>
      <div className={styles.section}><PublicProfileView p={preview.data} /></div>
    </>
  )
}

/** Team members: their own working hours and days off (their company runs the public profile). */
function MemberProfile() {
  const { t } = useTranslation()
  return (
    <>
      <h1>{t('settings.profile.title')}</h1>
      <p className={styles.intro}>{t('settings.profile.memberIntro')}</p>
      <ul className={accountStyles.menu}>
        <li><Link to="/work/profile/hours">{t('settings.hours.title')}</Link></li>
        <li><Link to="/work/profile/days-off">{t('settings.daysOff.title')}</Link></li>
        <li><Link to="/work/reviews">{t('reviews.received.memberTitle')}</Link></li>
      </ul>
    </>
  )
}
