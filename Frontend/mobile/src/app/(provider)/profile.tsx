import { useQuery } from '@tanstack/react-query'
import { router, type Href } from 'expo-router'
import { CalendarOff, ChevronRight, Clock, MapPin, Star, Wrench, type LucideIcon } from 'lucide-react-native'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { providerSettingsApi, type BookabilityReason, type ProviderProfile } from '../../api/providerSettings'
import { ApplicationCard } from '../../apply/ApplicationHome'
import { isEditable, usePendingApplication } from '../../apply/useApplication'
import { useMe } from '../../auth/useMe'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PhotoSlot, type SlotValue } from '../../components/PhotoSlot'
import { Avatar, Badges, Rating } from '../../components/ProviderBits'
import { PublicProfileView } from '../../components/PublicProfileView'
import { Screen } from '../../components/Screen'
import { Segments } from '../../components/Segments'
import { ErrorState, LoadingState } from '../../components/States'
import { TextField } from '../../components/TextField'
import { localDigits } from '../../i18n'
import { formatMonthYear, formatNumber } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'
import { useRefreshOnFocus } from '../../lib/useRefreshOnFocus'
import { color, radius, space, touchTarget } from '../../theme'
import { settingsKey } from '../../work/queryKeys'
import { settingsErrorText } from '../../work/settings/settingsErrorText'
import { useSettingsSave, type SettingsSave } from '../../work/settings/useSettingsSave'

/** Where each "not bookable" reason can be fixed. */
const fixAt: Partial<Record<BookabilityReason, Href>> = {
  OffDuty: '/(provider)', NoActiveRates: '/work/settings/services', NoAreas: '/work/settings/areas', NoHours: '/work/settings/hours',
}

/**
 * P-18 My profile. "Edit": whether customers can book you and what to fix, photo and about text, labels, and the
 * settings (services and rates, areas, hours, days off). "Public view": exactly what customers see (C-07). Team
 * members have no public profile of their own: they get their hours and days off. Before approval: the application.
 */
export default function Profile() {
  const { t, i18n } = useTranslation()
  const me = useMe()
  const pending = usePendingApplication()
  const [view, setView] = useState<'edit' | 'public'>('edit')
  if (pending.failed) return <Screen title={t('settings.profile.title')}><ErrorState error={pending.failed.error} onRetry={() => void pending.failed?.refetch()} /></Screen>
  if (pending.loading || !me.data) return <Screen title={t('settings.profile.title')}><LoadingState /></Screen>
  if (pending.app) {
    const app = pending.app
    return (
      <Screen title={t('settings.profile.title')}>
        <AppText tone="muted">{t('mobile.profileAfterApproval')}</AppText>
        <ApplicationCard app={app} done={app.steps.filter((s) => s.state === 'Complete').length} editable={isEditable(app.status)}
          n={(v) => localDigits(v, i18n.language)} />
      </Screen>
    )
  }
  if (me.data.activeRole === 'CompanyMember') return <MemberProfile />

  return view === 'public' ? <PublicView view={view} setView={setView} /> : <EditView view={view} setView={setView} />
}

type ViewSwitch = { view: 'edit' | 'public'; setView: (v: 'edit' | 'public') => void }

function ViewTabs({ view, setView }: ViewSwitch) {
  const { t } = useTranslation()
  return (
    <Segments label={t('settings.profile.viewLabel')} value={view} onChange={setView} testID="profile-view"
      options={[{ value: 'edit', label: t('settings.profile.edit') }, { value: 'public', label: t('settings.profile.public') }]} />
  )
}

function EditView(props: ViewSwitch) {
  const { t, i18n } = useTranslation()
  const profile = useQuery({ queryKey: settingsKey.profile, queryFn: providerSettingsApi.profile })
  const save = useSettingsSave(settingsKey.profile, providerSettingsApi.saveProfile)
  useRefreshOnFocus(profile.refetch)
  const title = t('settings.profile.title')
  if (profile.isError) return <Screen title={title}><ViewTabs {...props} /><ErrorState error={profile.error} onRetry={() => void profile.refetch()} /></Screen>
  if (!profile.data) return <Screen title={title}><ViewTabs {...props} /><LoadingState /></Screen>
  const p = profile.data.data
  const company = p.type === 'Company'
  const lang = i18n.language

  return (
    <Screen title={title} onRefresh={() => void profile.refetch()} refreshing={profile.isRefetching}>
      <ViewTabs {...props} />
      <Bookability profile={p} />
      <Card style={{ gap: space[3] }}>
        <View style={styles.header}>
          <Avatar name={p.displayName} photo={p.photo} size={68} />
          <View style={{ flex: 1, gap: 4 }}>
            <AppText variant="h2">{p.displayName}</AppText>
            <View style={styles.meta}>
              <Rating average={p.ratingAverage} count={p.ratingCount} isNew={p.ratingCount < 3} />
              <AppText variant="small" tone="muted">{t('provider.jobs', { count: p.completedJobCount, n: formatNumber(p.completedJobCount, lang) })}</AppText>
            </View>
            {p.memberSince ? <AppText variant="small" tone="muted">{t('provider.memberSince', { date: formatMonthYear(p.memberSince, lang) })}</AppText> : null}
          </View>
        </View>
        <AppText variant="small" tone="muted">{t(company ? 'settings.profile.nameNoteCompany' : 'settings.profile.nameNote')}</AppText>
        {p.badges.length > 0 && <Badges explain badges={p.badges.map((b) => ({ badge: b.badge, categoryName: b.category }))} />}
      </Card>

      <AppText variant="h2">{t('settings.profile.settingsTitle')}</AppText>
      <Card style={{ paddingVertical: space[1], gap: 0 }}>
        <MenuRow Icon={Wrench} label={t('settings.services.title')} to="/work/settings/services" testID="menu-services" />
        <MenuRow Icon={MapPin} label={t('settings.areas.title')} to="/work/settings/areas" testID="menu-areas" line />
        <MenuRow Icon={Clock} label={t(company ? 'settings.hours.titleCompany' : 'settings.hours.title')} to="/work/settings/hours" testID="menu-hours" line />
        <MenuRow Icon={CalendarOff} label={t(company ? 'settings.daysOff.titleCompany' : 'settings.daysOff.title')} to="/work/settings/days-off" testID="menu-days-off" line />
        <MenuRow Icon={Star} label={t('reviews.received.title')} to="/work/reviews" testID="menu-reviews" line />
      </Card>

      <AboutForm key={profile.data.etag} versioned={profile.data} save={save} />

      {!company && (
        <Card style={{ gap: space[1] }}>
          <AppText variant="h2">{t('settings.profile.identityTitle')}</AppText>
          <AppText variant="small" tone="muted">{t('settings.profile.identityNote')}</AppText>
          <Button variant="link" label={t('apply.status.contactSupport')} onPress={() => router.push('/cases/new')} />
        </Card>
      )}
    </Screen>
  )
}

function MenuRow({ Icon, label, to, line, testID }: { Icon: LucideIcon; label: string; to: Href; line?: boolean; testID?: string }) {
  return (
    <Pressable accessibilityRole="button" onPress={() => router.push(to)} testID={testID}
      style={({ pressed }) => [styles.menuRow, line && styles.line, pressed && { backgroundColor: color.primarySubtle }]}>
      <View style={styles.menuIcon}><Icon color={color.primary} size={20} /></View>
      <AppText variant="bodyStrong" style={{ flex: 1 }}>{label}</AppText>
      <ChevronRight color={color.textMuted} size={20} />
    </Pressable>
  )
}

/** Whether customers can book you now, and a way to fix each reason they can't (FR-WRK-010, FR-CAT-009). */
function Bookability({ profile }: { profile: ProviderProfile }) {
  const { t, i18n } = useTranslation()
  const b = profile.bookability
  if (b.isBookable && b.outOfRangeServiceCount === 0) return <Banner tone="success">{t('settings.bookable.yes')}</Banner>
  const reasons: { key: string; text: string; to?: Href }[] = [
    ...b.reasons.map((r) => ({ key: r, text: t(`settings.bookable.reason.${r}`), to: fixAt[r] })),
    ...(b.outOfRangeServiceCount > 0 ? [{
      key: 'range', to: '/work/settings/services' as Href,
      text: t('settings.bookable.outOfRange', { count: b.outOfRangeServiceCount, n: formatNumber(b.outOfRangeServiceCount, i18n.language) }),
    }] : []),
  ]
  return (
    <View style={styles.warn} testID="bookability">
      <AppText variant="bodyStrong" style={{ color: color.warning }}>{t(b.isBookable ? 'settings.bookable.yesBut' : 'settings.bookable.no')}</AppText>
      {reasons.map((r) => (
        <View key={r.key} style={styles.reason}>
          <AppText style={{ flex: 1 }}>• {r.text}</AppText>
          {r.to && <Button variant="link" label={t('settings.bookable.fix')} onPress={() => router.push(r.to!)} />}
        </View>
      ))}
    </View>
  )
}

type ProfileBody = Parameters<typeof providerSettingsApi.saveProfile>[0]

/** Photo and "about" text in English and Nepali (P-18 profile basics; photo rules as P-02). */
function AboutForm({ versioned, save }: { versioned: { data: ProviderProfile; etag: string | null }; save: SettingsSave<ProfileBody, unknown> }) {
  const { t } = useTranslation()
  const online = useOnline()
  const p = versioned.data
  const [photo, setPhoto] = useState<SlotValue>(p.photo ? { existing: true, previewUri: p.photo.url } : {})
  const [bioEn, setBioEn] = useState(p.bioEn ?? '')
  const [bioNe, setBioNe] = useState(p.bioNe ?? '')
  const field = (name: string) => {
    const codes = (save.error as { fieldErrors?: Record<string, string[]> } | null)?.fieldErrors?.[name]
    return codes?.length ? t(`errors.field.${codes[0]}`, { defaultValue: t('errors.field.INVALID_VALUE') }) : undefined
  }

  function submit() {
    save.mutate({
      etag: versioned.etag,
      body: {
        photoUploadId: photo.uploadId ?? null, removePhoto: !photo.uploadId && !photo.existing && !!p.photo,
        bioEn: bioEn.trim() || null, bioNe: bioNe.trim() || null,
      },
    })
  }

  return (
    <Card style={{ gap: space[3] }}>
      <AppText variant="h2">{t('settings.profile.aboutTitle')}</AppText>
      {save.isSuccess && <Banner tone="success">{t('settings.saved')}</Banner>}
      {save.isError && <Banner tone="danger">{settingsErrorText(t, save.error)}</Banner>}
      <PhotoSlot label={t('apply.personal.photo')} helper={t('apply.personal.photoHelpIndividual')} purpose="ProfilePhoto"
        camera="front" value={photo} onChange={setPhoto} error={field('photoUploadId')} testID="profile-photo" />
      {(photo.existing || photo.uploadId) && (
        <Button variant="link" label={t('settings.profile.removePhoto')} onPress={() => setPhoto({})} testID="remove-photo" />
      )}
      <TextField label={t('settings.profile.bioEn')} helper={t('settings.profile.bioHelp')} maxLength={500} multiline
        value={bioEn} onChangeText={setBioEn} error={field('bioEn')} testID="bio-en" />
      <TextField label={t('settings.profile.bioNe')} maxLength={500} multiline value={bioNe} onChangeText={setBioNe}
        error={field('bioNe')} testID="bio-ne" />
      <Button label={t('settings.save')} disabled={!online} busy={save.isPending} onPress={submit} testID="about-save" />
    </Card>
  )
}

function PublicView(props: ViewSwitch) {
  const { t } = useTranslation()
  const preview = useQuery({ queryKey: settingsKey.preview, queryFn: providerSettingsApi.preview })
  return (
    <Screen title={t('settings.profile.title')} onRefresh={() => void preview.refetch()} refreshing={preview.isRefetching}>
      <ViewTabs {...props} />
      {preview.isError ? <ErrorState error={preview.error} onRetry={() => void preview.refetch()} />
        : !preview.data ? <LoadingState /> : (
          <>
            <Banner tone="info">{t('settings.profile.publicNote')}</Banner>
            <PublicProfileView p={preview.data} />
          </>
        )}
    </Screen>
  )
}

/** Team members: their own working hours and days off (their company runs the public profile). */
function MemberProfile() {
  const { t } = useTranslation()
  return (
    <Screen title={t('settings.profile.title')}>
      <AppText tone="muted">{t('settings.profile.memberIntro')}</AppText>
      <Card style={{ paddingVertical: space[1], gap: 0 }}>
        <MenuRow Icon={Clock} label={t('settings.hours.title')} to="/work/settings/hours" testID="menu-hours" />
        <MenuRow Icon={CalendarOff} label={t('settings.daysOff.title')} to="/work/settings/days-off" testID="menu-days-off" line />
        <MenuRow Icon={Star} label={t('reviews.received.memberTitle')} to="/work/reviews" testID="menu-reviews" line />
      </Card>
    </Screen>
  )
}

const styles = StyleSheet.create({
  header: { flexDirection: 'row', alignItems: 'center', gap: space[3] },
  meta: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: space[2] },
  menuRow: { flexDirection: 'row', alignItems: 'center', gap: space[3], minHeight: touchTarget + 8 },
  menuIcon: { width: 36, height: 36, borderRadius: radius.full, backgroundColor: color.primarySubtle, alignItems: 'center', justifyContent: 'center' },
  line: { borderTopWidth: 1, borderTopColor: color.border },
  warn: { backgroundColor: color.warningSubtle, borderRadius: radius.sm, borderLeftWidth: 4, borderLeftColor: color.warning, padding: space[3], gap: space[1] },
  reason: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
})
