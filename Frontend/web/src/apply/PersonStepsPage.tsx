import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { AreaPicker, type AreaPath } from '../account/AreaPicker'
import { accountApi } from '../api/account'
import type { Application, StepBodies, Versioned } from '../api/applications'
import { Checkbox, ChoiceGroup, SelectField, TextField } from '../components/Form'
import { fieldErrorText } from '../components/errorText'
import { formStyles } from '../components/formStyles'
import styles from './Apply.module.css'
import { FileSlot, type SlotValue } from './FileSlot'
import { StepFrame } from './StepFrame'
import { useSaveStep } from './useApplication'

const localPhone = (phone: string | null | undefined) => (phone ?? '').replace(/^\+977/, '')
const genders = ['Female', 'Male', 'Other', 'PreferNotToSay'] as const
/** No birth date after the day the page loaded (the 18+ check itself is on the server). */
const latestBirthDate = new Date().toISOString().slice(0, 10)

/** P-02 Personal details. Only the person and verification staff see these (FR-WRK-011, FR-COM-018). */
export function PersonalStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t, i18n } = useTranslation()
  const save = useSaveStep(versioned, 'personal')
  const error = save.error
  const saved = versioned.data.data.personal
  const individual = versioned.data.type === 'Individual'
  const [name, setName] = useState(saved?.legalFullName ?? '')
  const [dob, setDob] = useState(saved?.dateOfBirth ?? '')
  const [gender, setGender] = useState(saved?.gender ?? '')
  const [photo, setPhoto] = useState<SlotValue>(saved?.photo ? { existing: true, uploadId: undefined } : {})
  const [area, setArea] = useState<AreaPath>({})
  const [address, setAddress] = useState(saved?.addressText ?? '')
  const [contactName, setContactName] = useState(saved?.emergencyContactName ?? '')
  const [contactPhone, setContactPhone] = useState(localPhone(saved?.emergencyContactPhone))
  const [relation, setRelation] = useState(saved?.emergencyContactRelation ?? '')
  const [missing, setMissing] = useState<string[]>([])
  const wardId = area.wardId ?? saved?.homeWardId ?? null
  const field = (name: string) => (missing.includes(name) ? t('errors.field.REQUIRED') : fieldErrorText(t, error, name))

  function build(): StepBodies['personal'] | null {
    const gaps = [
      !name.trim() && 'legalFullName', !dob && 'dateOfBirth', !address.trim() && 'addressText', !wardId && 'homeWardId',
      !contactName.trim() && 'emergencyContactName', !contactPhone.trim() && 'emergencyContactPhone',
      individual && !photo.uploadId && !photo.existing && 'photoUploadId',
    ].filter(Boolean) as string[]
    setMissing(gaps)
    if (gaps.length) return null
    return {
      legalFullName: name.trim(), dateOfBirth: dob, gender: gender || null,
      photoUploadId: photo.uploadId ?? saved?.photo?.fileId ?? null, addressText: address.trim(), homeWardId: wardId,
      emergencyContactName: contactName.trim(), emergencyContactPhone: contactPhone.replace(/\D/g, ''),
      emergencyContactRelation: relation.trim() || null,
    }
  }

  return (
    <StepFrame versioned={versioned} step="personal" save={save} title={t('apply.personal.title')} intro={t('apply.personal.intro')} build={build}>
      <FileSlot label={t('apply.personal.photo')} purpose="ProfilePhoto" value={photo} onChange={setPhoto}
        helper={t(individual ? 'apply.personal.photoHelpIndividual' : 'apply.personal.photoHelpMember')}
        error={field('photoUploadId')} />
      <TextField label={t('apply.personal.name')} value={name} onChange={(e) => setName(e.target.value)} maxLength={150}
        helper={t('apply.personal.nameHelp')} error={field('legalFullName')} autoComplete="name" />
      <TextField label={t('apply.personal.dob')} type="date" value={dob} onChange={(e) => setDob(e.target.value)}
        helper={t('apply.personal.dobHelp')} error={field('dateOfBirth')} max={latestBirthDate} />
      <ChoiceGroup legend={t('apply.personal.gender')} name="gender" value={gender} onChange={setGender}
        options={genders.map((g) => ({ value: g, label: t(`apply.personal.genderOption.${g}`) }))} />
      <div className={styles.section}>
        <h2>{t('apply.personal.home')}</h2>
        {saved?.homeWardId && !area.wardId && <p className={styles.muted}>{t('apply.personal.wardSaved')}</p>}
        <AreaPicker value={area} onChange={setArea} language={i18n.language} error={field('homeWardId')} />
        <TextField label={t('apply.personal.street')} value={address} onChange={(e) => setAddress(e.target.value)}
          maxLength={300} error={field('addressText')} />
      </div>
      <div className={styles.section}>
        <h2>{t('apply.personal.emergency')}</h2>
        <TextField label={t('apply.personal.contactName')} value={contactName} maxLength={150}
          onChange={(e) => setContactName(e.target.value)} error={field('emergencyContactName')} />
        <TextField label={t('apply.personal.contactPhone')} prefix="+977" inputMode="numeric" value={contactPhone}
          onChange={(e) => setContactPhone(e.target.value)} error={field('emergencyContactPhone')} placeholder="98XX-XXX-XXX" />
        <TextField label={t('apply.personal.relation')} value={relation} maxLength={50} onChange={(e) => setRelation(e.target.value)} />
      </div>
    </StepFrame>
  )
}

/** P-03 Identity documents and selfie. Private: only the person and verification staff (NFR-SEC-005). */
export function DocumentsStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t } = useTranslation()
  const save = useSaveStep(versioned, 'documents')
  const error = save.error
  const docs = versioned.data.data.documents
  const has = (type: string) => docs.some((d) => d.documentType === type)
  const savedKind = has('NationalIdFront') ? 'NationalId' : 'Citizenship'
  const front = docs.find((d) => d.documentType === `${savedKind}Front`)
  const [kind, setKind] = useState<'Citizenship' | 'NationalId'>(savedKind)
  const [frontSlot, setFront] = useState<SlotValue>({ existing: has(`${savedKind}Front`) })
  const [backSlot, setBack] = useState<SlotValue>({ existing: has(`${savedKind}Back`) })
  const [selfie, setSelfie] = useState<SlotValue>({ existing: has('Selfie') })
  const [number, setNumber] = useState(front?.documentNumber ?? '')
  const [districtId, setDistrictId] = useState<number | null>(front?.issueDistrictId ?? null)
  const [consent, setConsent] = useState(false)
  const [missing, setMissing] = useState<string[]>([])
  const field = (name: string) => (missing.includes(name) ? t('errors.field.REQUIRED') : fieldErrorText(t, error, name))
  const existingId = (type: string) => docs.find((d) => d.documentType === type)?.fileId ?? null

  function changeKind(next: string) {
    setKind(next as 'Citizenship' | 'NationalId')
    setFront({ existing: has(`${next}Front`) })
    setBack({ existing: has(`${next}Back`) })
  }

  function build(): StepBodies['documents'] | null {
    const gaps = [
      !frontSlot.uploadId && !frontSlot.existing && 'frontUploadId', !backSlot.uploadId && !backSlot.existing && 'backUploadId',
      !selfie.uploadId && !selfie.existing && 'selfieUploadId', number.trim().length < 3 && 'documentNumber',
      !districtId && 'issueDistrictId', !consent && 'consentGiven',
    ].filter(Boolean) as string[]
    setMissing(gaps)
    if (gaps.length) return null
    return {
      idDocumentKind: kind,
      frontUploadId: frontSlot.uploadId ?? existingId(`${kind}Front`),
      backUploadId: backSlot.uploadId ?? existingId(`${kind}Back`),
      selfieUploadId: selfie.uploadId ?? existingId('Selfie'),
      documentNumber: number.trim(), issueDistrictId: districtId, consentGiven: true,
    }
  }

  return (
    <StepFrame versioned={versioned} step="documents" save={save} title={t('apply.documents.title')} intro={t('apply.documents.privacy')} build={build}>
      <ChoiceGroup legend={t('apply.documents.kind')} name="kind" value={kind} onChange={changeKind}
        options={[{ value: 'Citizenship', label: t('apply.documents.citizenship') }, { value: 'NationalId', label: t('apply.documents.nationalId') }]} />
      <div className={styles.row2}>
        <FileSlot label={t('apply.documents.front')} purpose="KycDocument" value={frontSlot} onChange={setFront} error={field('frontUploadId')} camera="environment" />
        <FileSlot label={t('apply.documents.back')} purpose="KycDocument" value={backSlot} onChange={setBack} error={field('backUploadId')} camera="environment" />
      </div>
      <div className={styles.row2}>
        <TextField label={t('apply.documents.number')} value={number} maxLength={50} onChange={(e) => setNumber(e.target.value)}
          error={missing.includes('documentNumber') ? t('errors.field.MIN_LENGTH_3') : fieldErrorText(t, error, 'documentNumber')} />
        <DistrictSelect value={districtId} onChange={setDistrictId} error={field('issueDistrictId')} />
      </div>
      <FileSlot label={t('apply.documents.selfie')} helper={t('apply.documents.selfieHelp')} purpose="KycDocument"
        value={selfie} onChange={setSelfie} error={field('selfieUploadId')} camera="user" />
      <div className={styles.section}>
        <h2>{t('apply.documents.tipsTitle')}</h2>
        <p className={styles.muted}>{t('apply.documents.tips')}</p>
      </div>
      <Checkbox label={t('apply.documents.consent')} checked={consent} onChange={(e) => setConsent(e.target.checked)} />
      {missing.includes('consentGiven') && <span className={formStyles.error} role="alert">{t('apply.documents.consentNeeded')}</span>}
    </StepFrame>
  )
}

/** Issue district from every district in Nepal (not only the open service areas): province first, then district. */
function DistrictSelect({ value, onChange, error }: { value: number | null; onChange: (id: number | null) => void; error?: string }) {
  const { t, i18n } = useTranslation()
  const [provinceId, setProvinceId] = useState<number | null>(null)
  const provinces = useQuery({
    queryKey: ['areas-all', 'Province', i18n.language], staleTime: 10 * 60_000,
    queryFn: async () => (await accountApi.areas('Province', undefined, true)).items,
  })
  const districts = useQuery({
    queryKey: ['areas-all', 'District', provinceId, i18n.language], enabled: provinceId !== null, staleTime: 10 * 60_000,
    queryFn: async () => (await accountApi.areas('District', provinceId!, true)).items,
  })
  return (
    <div className={styles.plain}>
      <SelectField label={t('apply.documents.province')} value={provinceId ?? ''}
        onChange={(e) => { setProvinceId(Number(e.target.value) || null); onChange(null) }}>
        <option value="">{value && !provinceId ? t('apply.documents.districtSaved') : t('addresses.choose')}</option>
        {provinces.data?.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
      </SelectField>
      {provinceId !== null && (
        <SelectField label={t('apply.documents.district')} value={value ?? ''} error={error}
          onChange={(e) => onChange(Number(e.target.value) || null)}>
          <option value="">{districts.isFetching ? t('state.loading') : t('addresses.choose')}</option>
          {districts.data?.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
        </SelectField>
      )}
      {provinceId === null && error && <span className={formStyles.error} role="alert">{error}</span>}
    </div>
  )
}
