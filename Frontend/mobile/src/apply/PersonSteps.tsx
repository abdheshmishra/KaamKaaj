import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import type { Application, StepBodies, Versioned } from '../api/applications'
import { AppText } from '../components/AppText'
import { AreaPicker, type AreaPath } from '../components/AreaPicker'
import { Card } from '../components/Card'
import { Checkbox } from '../components/Checkbox'
import { Chips, ChoiceList } from '../components/Choice'
import { PhotoSlot, type SlotValue } from '../components/PhotoSlot'
import { TextField } from '../components/TextField'
import { fieldErrorText } from '../lib/errorText'
import { space } from '../theme'
import { BirthDateField, DistrictSelect } from './DateParts'
import { StepFrame } from './StepFrame'
import { useSaveStep } from './useApplication'

const localPhone = (phone: string | null | undefined) => (phone ?? '').replace(/^\+977/, '')
const genders = ['Female', 'Male', 'Other', 'PreferNotToSay'] as const

/** P-02 Personal details. Only the person and verification staff see these (FR-WRK-011, FR-COM-018). */
export function PersonalStep({ versioned }: { versioned: Versioned<Application> }) {
  const { t } = useTranslation()
  const save = useSaveStep(versioned, 'personal')
  const error = save.error
  const saved = versioned.data.data.personal
  const individual = versioned.data.type === 'Individual'
  const [name, setName] = useState(saved?.legalFullName ?? '')
  const [dob, setDob] = useState(saved?.dateOfBirth ?? '')
  const [gender, setGender] = useState(saved?.gender ?? '')
  const [photo, setPhoto] = useState<SlotValue>(saved?.photo ? { existing: true, previewUri: saved.photo.url } : {})
  const [area, setArea] = useState<AreaPath>({})
  const [address, setAddress] = useState(saved?.addressText ?? '')
  const [contactName, setContactName] = useState(saved?.emergencyContactName ?? '')
  const [contactPhone, setContactPhone] = useState(localPhone(saved?.emergencyContactPhone))
  const [relation, setRelation] = useState(saved?.emergencyContactRelation ?? '')
  const [missing, setMissing] = useState<string[]>([])
  const wardId = area.wardId ?? saved?.homeWardId ?? null
  const field = (key: string) => (missing.includes(key) ? t('errors.field.REQUIRED') : fieldErrorText(t, error, key))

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
      <PhotoSlot label={t('apply.personal.photo')} purpose="ProfilePhoto" camera="front" value={photo} onChange={setPhoto}
        helper={t(individual ? 'apply.personal.photoHelpIndividual' : 'apply.personal.photoHelpMember')}
        error={field('photoUploadId')} testID="photo" />
      <TextField label={t('apply.personal.name')} value={name} onChangeText={setName} maxLength={150} autoComplete="name"
        helper={t('apply.personal.nameHelp')} error={field('legalFullName')} testID="legal-name" />
      <BirthDateField label={t('apply.personal.dob')} helper={t('apply.personal.dobHelp')} value={dob} onChange={setDob} error={field('dateOfBirth')} />
      <Chips label={t('apply.personal.gender')} value={gender} onChange={setGender} wrap testID="gender"
        options={genders.map((g) => ({ value: g, label: t(`apply.personal.genderOption.${g}`) }))} />
      <Card style={{ gap: space[3] }}>
        <AppText variant="h2">{t('apply.personal.home')}</AppText>
        {saved?.homeWardId && !area.wardId ? <AppText variant="small" tone="muted">{t('apply.personal.wardSaved')}</AppText> : null}
        <AreaPicker value={area} onChange={setArea} error={field('homeWardId')} />
        <TextField label={t('apply.personal.street')} value={address} onChangeText={setAddress} maxLength={300}
          error={field('addressText')} testID="street" />
      </Card>
      <Card style={{ gap: space[3] }}>
        <AppText variant="h2">{t('apply.personal.emergency')}</AppText>
        <TextField label={t('apply.personal.contactName')} value={contactName} maxLength={150} onChangeText={setContactName}
          error={field('emergencyContactName')} testID="contact-name" />
        <TextField label={t('apply.personal.contactPhone')} prefix="+977" keyboardType="number-pad" value={contactPhone}
          onChangeText={setContactPhone} error={field('emergencyContactPhone')} placeholder="98XX-XXX-XXX" testID="contact-phone" />
        <TextField label={t('apply.personal.relation')} value={relation} maxLength={50} onChangeText={setRelation} testID="relation" />
      </Card>
    </StepFrame>
  )
}

/** P-03 ID documents and selfie, by camera. Private: only the person and verification staff (NFR-SEC-005). */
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
  const field = (key: string) => (missing.includes(key) ? t('errors.field.REQUIRED') : fieldErrorText(t, error, key))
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
      <ChoiceList label={t('apply.documents.kind')} value={kind} onChange={changeKind} testID="id-kind"
        options={[{ value: 'Citizenship', label: t('apply.documents.citizenship') }, { value: 'NationalId', label: t('apply.documents.nationalId') }]} />
      <Card style={{ gap: space[1] }}>
        <AppText variant="bodyStrong">{t('apply.documents.tipsTitle')}</AppText>
        <AppText variant="small" tone="muted">{t('apply.documents.tips')}</AppText>
      </Card>
      <PhotoSlot label={t('apply.documents.front')} purpose="KycDocument" value={frontSlot} onChange={setFront} error={field('frontUploadId')} testID="id-front" />
      <PhotoSlot label={t('apply.documents.back')} purpose="KycDocument" value={backSlot} onChange={setBack} error={field('backUploadId')} testID="id-back" />
      <TextField label={t('apply.documents.number')} value={number} maxLength={50} onChangeText={setNumber} testID="id-number"
        error={missing.includes('documentNumber') ? t('errors.field.MIN_LENGTH_3') : fieldErrorText(t, error, 'documentNumber')} />
      <DistrictSelect value={districtId} onChange={setDistrictId} error={field('issueDistrictId')} />
      <PhotoSlot label={t('apply.documents.selfie')} helper={t('apply.documents.selfieHelp')} purpose="KycDocument" camera="front"
        value={selfie} onChange={setSelfie} error={field('selfieUploadId')} testID="selfie" />
      <View style={{ gap: space[1] }}>
        <Checkbox label={t('apply.documents.consent')} checked={consent} onChange={setConsent} testID="consent" />
        {missing.includes('consentGiven') && <AppText variant="small" tone="danger">{t('apply.documents.consentNeeded')}</AppText>}
      </View>
    </StepFrame>
  )
}
