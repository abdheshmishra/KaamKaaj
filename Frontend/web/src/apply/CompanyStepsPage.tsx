import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { AreaPicker, type AreaPath } from '../account/AreaPicker'
import { formatPhone } from '../account/phone'
import type { Application, StepBodies, Versioned } from '../api/applications'
import { useMe } from '../auth/useMe'
import { Checkbox, TextField } from '../components/Form'
import { fieldErrorText } from '../components/errorText'
import { formStyles } from '../components/formStyles'
import styles from './Apply.module.css'
import { FileSlot, type SlotValue } from './FileSlot'
import { StepFrame } from './StepFrame'
import { useSaveStep } from './useApplication'

const localPhone = (phone: string | null | undefined) => (phone ?? '').replace(/^\+977/, '')

/** CO-01 Company details. The trade name is public; the rest is for verification (FR-COM-001). */
export function CompanyStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t, i18n } = useTranslation()
  const save = useSaveStep(versioned, 'company')
  const error = save.error
  const me = useMe()
  const saved = versioned.data.data.company
  const [form, setForm] = useState({
    legalName: saved?.legalName ?? '', tradeName: saved?.tradeName ?? '', registrationNo: saved?.registrationNo ?? '',
    panVatNo: saved?.panVatNo ?? '', officeAddressText: saved?.officeAddressText ?? '',
    contactPhone: localPhone(saved?.contactPhone), email: saved?.email ?? '', representativeTitle: saved?.representativeTitle ?? '',
  })
  const [area, setArea] = useState<AreaPath>({})
  const [logo, setLogo] = useState<SlotValue>({ existing: !!saved?.logo })
  const [missing, setMissing] = useState<string[]>([])
  const wardId = area.wardId ?? saved?.officeWardId ?? null
  const field = (name: string) => (missing.includes(name) ? t('errors.field.REQUIRED') : fieldErrorText(t, error, name))
  const text = (name: keyof typeof form, label: string, extra: Record<string, unknown> = {}) => (
    <TextField label={label} value={form[name]} onChange={(e) => setForm({ ...form, [name]: e.target.value })}
      error={field(name)} {...extra} />
  )

  function build(): StepBodies['company'] | null {
    const required: (keyof typeof form)[] = ['legalName', 'tradeName', 'registrationNo', 'panVatNo', 'officeAddressText', 'contactPhone', 'representativeTitle']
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
      <div className={styles.row2}>
        {text('registrationNo', t('apply.company.registrationNo'), { maxLength: 50 })}
        {text('panVatNo', t('apply.company.panVatNo'), { inputMode: 'numeric', maxLength: 14, helper: t('apply.company.panHelp') })}
      </div>
      <div className={styles.section}>
        <h2>{t('apply.company.office')}</h2>
        {saved?.officeWardId && !area.wardId && <p className={styles.muted}>{t('apply.personal.wardSaved')}</p>}
        <AreaPicker value={area} onChange={setArea} language={i18n.language} error={field('officeWardId')} />
        {text('officeAddressText', t('apply.personal.street'), { maxLength: 300 })}
      </div>
      <div className={styles.row2}>
        {text('contactPhone', t('apply.company.contactPhone'), { prefix: '+977', inputMode: 'numeric', helper: t('apply.company.contactHelp') })}
        {text('email', t('apply.company.email'), { type: 'email', maxLength: 256 })}
      </div>
      <div className={styles.section}>
        <h2>{t('apply.company.representative')}</h2>
        <p className={styles.muted}>{me.data?.fullName} · {formatPhone(me.data?.phone ?? null)}</p>
        {text('representativeTitle', t('apply.company.representativeTitle'), { maxLength: 100, placeholder: t('apply.company.titleExample') })}
      </div>
      <FileSlot label={t('apply.company.logo')} helper={t('apply.company.logoHelp')} purpose="ProfilePhoto" value={logo} onChange={setLogo} />
    </StepFrame>
  )
}

/** CO-02 Business documents: registration, PAN/VAT certificate and authority letter (PDF or photo). */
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
  const field = (name: string) => (missing.includes(name) ? t('errors.field.REQUIRED') : fieldErrorText(t, error, name))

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
    <StepFrame versioned={versioned} step="company-documents" save={save} title={t('apply.companyDocs.title')} intro={t('apply.companyDocs.intro')} build={build}>
      <FileSlot label={t('apply.companyDocs.registration')} purpose="KycDocument" allowPdf value={registration} onChange={setRegistration} error={field('registrationCertificateUploadId')} />
      <FileSlot label={t('apply.companyDocs.pan')} purpose="KycDocument" allowPdf value={pan} onChange={setPan} error={field('panVatCertificateUploadId')} />
      <FileSlot label={t('apply.companyDocs.letter')} helper={t('apply.companyDocs.letterHelp')} purpose="KycDocument" allowPdf value={letter} onChange={setLetter} error={field('authorityLetterUploadId')} />
      <Checkbox label={t('apply.documents.consent')} checked={consent} onChange={(e) => setConsent(e.target.checked)} />
      {missing.includes('consentGiven') && <span className={formStyles.error} role="alert">{t('apply.documents.consentNeeded')}</span>}
    </StepFrame>
  )
}
