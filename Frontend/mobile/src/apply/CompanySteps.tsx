import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import type { Application, StepBodies, Versioned } from '../api/applications'
import { useMe } from '../auth/useMe'
import { AppText } from '../components/AppText'
import { AreaPicker, type AreaPath } from '../components/AreaPicker'
import { Card } from '../components/Card'
import { Checkbox } from '../components/Checkbox'
import { PhotoSlot, type SlotValue } from '../components/PhotoSlot'
import { TextField } from '../components/TextField'
import { fieldErrorText } from '../lib/errorText'
import { formatPhone } from '../lib/phone'
import { space } from '../theme'
import { StepFrame } from './StepFrame'
import { useSaveStep } from './useApplication'

const localPhone = (phone: string | null | undefined) => (phone ?? '').replace(/^\+977/, '')
type CompanyForm = {
  legalName: string; tradeName: string; registrationNo: string; panVatNo: string; officeAddressText: string
  contactPhone: string; email: string; representativeTitle: string
}

/** CO-01 Company details. The trade name is public; the rest is for verification (FR-COM-001). */
export function CompanyStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t } = useTranslation()
  const save = useSaveStep(versioned, 'company')
  const error = save.error
  const me = useMe()
  const saved = versioned.data.data.company
  const [form, setForm] = useState<CompanyForm>({
    legalName: saved?.legalName ?? '', tradeName: saved?.tradeName ?? '', registrationNo: saved?.registrationNo ?? '',
    panVatNo: saved?.panVatNo ?? '', officeAddressText: saved?.officeAddressText ?? '',
    contactPhone: localPhone(saved?.contactPhone), email: saved?.email ?? '', representativeTitle: saved?.representativeTitle ?? '',
  })
  const [area, setArea] = useState<AreaPath>({})
  const [logo, setLogo] = useState<SlotValue>(saved?.logo ? { existing: true, previewUri: saved.logo.url } : {})
  const [missing, setMissing] = useState<string[]>([])
  const wardId = area.wardId ?? saved?.officeWardId ?? null
  const field = (key: string) => (missing.includes(key) ? t('errors.field.REQUIRED') : fieldErrorText(t, error, key))
  const text = (key: keyof CompanyForm, label: string, extra: Partial<React.ComponentProps<typeof TextField>> = {}) => (
    <TextField label={label} value={form[key]} onChangeText={(v) => setForm({ ...form, [key]: v })} error={field(key)}
      testID={`company-${key}`} {...extra} />
  )

  function build(): StepBodies['company'] | null {
    const required: (keyof CompanyForm)[] = ['legalName', 'tradeName', 'registrationNo', 'panVatNo', 'officeAddressText', 'contactPhone', 'representativeTitle']
    const gaps: string[] = required.filter((k) => !form[k].trim())
    if (!wardId) gaps.push('officeWardId')
    setMissing(gaps)
    if (gaps.length) return null
    return {
      legalName: form.legalName.trim(), tradeName: form.tradeName.trim(), registrationNo: form.registrationNo.trim(),
      panVatNo: form.panVatNo.replace(/\D/g, ''), officeAddressText: form.officeAddressText.trim(), officeWardId: wardId,
      contactPhone: form.contactPhone.replace(/\D/g, ''), email: form.email.trim() || null,
      representativeTitle: form.representativeTitle.trim(), logoUploadId: logo.uploadId ?? saved?.logo?.fileId ?? null,
    }
  }

  return (
    <StepFrame versioned={versioned} step="company" save={save} title={t('apply.company.title')} intro={t('apply.company.intro')} build={build}>
      {text('legalName', t('apply.company.legalName'), { maxLength: 200 })}
      {text('tradeName', t('apply.company.tradeName'), { maxLength: 150, helper: t('apply.company.tradeNameHelp') })}
      {text('registrationNo', t('apply.company.registrationNo'), { maxLength: 50 })}
      {text('panVatNo', t('apply.company.panVatNo'), { keyboardType: 'number-pad', maxLength: 14, helper: t('apply.company.panHelp') })}
      <Card style={{ gap: space[3] }}>
        <AppText variant="h2">{t('apply.company.office')}</AppText>
        {saved?.officeWardId && !area.wardId ? <AppText variant="small" tone="muted">{t('apply.personal.wardSaved')}</AppText> : null}
        <AreaPicker value={area} onChange={setArea} error={field('officeWardId')} />
        {text('officeAddressText', t('apply.personal.street'), { maxLength: 300 })}
      </Card>
      {text('contactPhone', t('apply.company.contactPhone'), { prefix: '+977', keyboardType: 'number-pad', helper: t('apply.company.contactHelp') })}
      {text('email', t('apply.company.email'), { keyboardType: 'email-address', autoCapitalize: 'none', maxLength: 256 })}
      <Card style={{ gap: space[3] }}>
        <AppText variant="h2">{t('apply.company.representative')}</AppText>
        <AppText variant="small" tone="muted">{me.data?.fullName} · {formatPhone(me.data?.phone ?? null)}</AppText>
        {text('representativeTitle', t('apply.company.representativeTitle'), { maxLength: 100, placeholder: t('apply.company.titleExample') })}
      </Card>
      <PhotoSlot label={t('apply.company.logo')} helper={t('apply.company.logoHelp')} purpose="ProfilePhoto" value={logo} onChange={setLogo} testID="logo" />
    </StepFrame>
  )
}

/**
 * CO-02 Business documents: registration, PAN/VAT certificate and authority letter, photographed with the camera.
 * PDFs can be sent from the website (no file picker in the app, D-090).
 */
export function CompanyDocumentsStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t } = useTranslation()
  const save = useSaveStep(versioned, 'company-documents')
  const error = save.error
  const docs = versioned.data.data.documents
  const existing = (type: string) => docs.find((d) => d.documentType === type)?.fileId ?? null
  const [registration, setRegistration] = useState<SlotValue>({ existing: !!existing('CompanyRegistration') })
  const [pan, setPan] = useState<SlotValue>({ existing: !!existing('PanVatCertificate') })
  const [letter, setLetter] = useState<SlotValue>({ existing: !!existing('AuthorityLetter') })
  const [consent, setConsent] = useState(false)
  const [missing, setMissing] = useState<string[]>([])
  const field = (key: string) => (missing.includes(key) ? t('errors.field.REQUIRED') : fieldErrorText(t, error, key))

  function build(): StepBodies['company-documents'] | null {
    const gaps = [
      !registration.uploadId && !registration.existing && 'registrationCertificateUploadId',
      !pan.uploadId && !pan.existing && 'panVatCertificateUploadId',
      !letter.uploadId && !letter.existing && 'authorityLetterUploadId', !consent && 'consentGiven',
    ].filter(Boolean) as string[]
    setMissing(gaps)
    if (gaps.length) return null
    return {
      registrationCertificateUploadId: registration.uploadId ?? existing('CompanyRegistration'),
      panVatCertificateUploadId: pan.uploadId ?? existing('PanVatCertificate'),
      authorityLetterUploadId: letter.uploadId ?? existing('AuthorityLetter'), consentGiven: true,
    }
  }

  return (
    <StepFrame versioned={versioned} step="company-documents" save={save} title={t('apply.companyDocs.title')}
      intro={`${t('apply.companyDocs.intro')} ${t('mobile.pdfOnWebsite')}`} build={build}>
      <PhotoSlot label={t('apply.companyDocs.registration')} purpose="KycDocument" value={registration} onChange={setRegistration}
        error={field('registrationCertificateUploadId')} testID="doc-registration" />
      <PhotoSlot label={t('apply.companyDocs.pan')} purpose="KycDocument" value={pan} onChange={setPan}
        error={field('panVatCertificateUploadId')} testID="doc-pan" />
      <PhotoSlot label={t('apply.companyDocs.letter')} helper={t('apply.companyDocs.letterHelp')} purpose="KycDocument" value={letter}
        onChange={setLetter} error={field('authorityLetterUploadId')} testID="doc-letter" />
      <View style={{ gap: space[1] }}>
        <Checkbox label={t('apply.documents.consent')} checked={consent} onChange={setConsent} testID="consent" />
        {missing.includes('consentGiven') && <AppText variant="small" tone="danger">{t('apply.documents.consentNeeded')}</AppText>}
      </View>
    </StepFrame>
  )
}
