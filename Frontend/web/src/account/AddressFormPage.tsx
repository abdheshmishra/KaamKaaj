import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { accountApi, type Address, type GeoArea, type GeoLevel } from '../api/account'
import { ApiError, newIdempotencyKey } from '../api/client'
import { Button } from '../components/Button'
import { Banner, Checkbox, ChoiceGroup, SelectField, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText, fieldErrorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { localDigits } from '../i18n'
import { addressesKey } from './queryKeys'

const presetLabels = ['Home', 'Work'] as const

/** C-11 add / edit. The map pin waits for the map provider decision (D-009); the address works without it (D-020). */
export function AddressFormPage() {
  const { addressId } = useParams()
  const existing = useQuery({
    queryKey: [...addressesKey, addressId], queryFn: () => accountApi.address(addressId!), enabled: !!addressId,
  })
  if (!addressId) return <AddressForm />
  if (existing.isError) return <ErrorState error={existing.error} onRetry={() => void existing.refetch()} />
  if (!existing.data) return <LoadingState />
  return <AddressForm address={existing.data} />
}

function AddressForm({ address }: { address?: Address }) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const location = useLocation()
  const firstAddress = (location.state as { firstAddress?: boolean } | null)?.firstAddress === true
  const queryClient = useQueryClient()
  const online = useOnline()
  const idempotencyKey = useRef(newIdempotencyKey()) // One per screen, reused on retry (NFR-REL-001).

  const initialLabel = address?.label ?? 'Home'
  const preset = presetLabels.find((label) => label === initialLabel)
  const [labelChoice, setLabelChoice] = useState<string>(preset ?? 'Other')
  const [otherLabel, setOtherLabel] = useState(preset ? '' : initialLabel)
  const [area, setArea] = useState<AreaPath>({
    districtId: address?.ward.district.districtId,
    municipalityId: address?.ward.municipality.municipalityId,
    wardId: address?.ward.wardId,
  })
  const [street, setStreet] = useState(address?.streetLandmark ?? '')
  const [isDefault, setIsDefault] = useState(address?.isDefault ?? firstAddress)
  const [checks, setChecks] = useState<Record<string, string | undefined>>({})

  const label = labelChoice === 'Other' ? otherLabel.trim() : labelChoice
  const labelText = (value: string) => value === 'Home' ? t('addresses.home') : value === 'Work' ? t('addresses.work')
    : t('addresses.other')

  const save = useMutation({
    mutationFn: () => {
      const input = { label, wardId: area.wardId!, streetLandmark: street.trim(), isDefault }
      return address
        ? accountApi.updateAddress(address.addressId, input, address.etag)
        : accountApi.addAddress(input, idempotencyKey.current)
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: addressesKey })
      void navigate(firstAddress ? '/' : '/account/addresses', { replace: true, state: { saved: true } })
    },
  })

  function submit(event: FormEvent) {
    event.preventDefault()
    const found = {
      label: label ? undefined : t('errors.field.REQUIRED'),
      ward: area.wardId ? undefined : t('addresses.chooseWard'),
      street: street.trim() ? undefined : t('errors.field.REQUIRED'),
    }
    setChecks(found)
    if (!found.label && !found.ward && !found.street) save.mutate()
  }

  const areaClosed = save.error instanceof ApiError && save.error.status === 422 && !Object.keys(save.error.fieldErrors).length
  const wardError = checks.ward ?? fieldErrorText(t, save.error, 'wardId') ?? (areaClosed ? t('addresses.areaClosed') : undefined)
  const streetError = checks.street ?? fieldErrorText(t, save.error, 'streetLandmark')
  const labelError = checks.label ?? fieldErrorText(t, save.error, 'label')
  const anyFieldError = wardError || streetError || labelError

  return (
    <>
      <h1>{address ? t('addresses.editTitle') : firstAddress ? t('addresses.firstTitle') : t('addresses.addTitle')}</h1>
      <form className={formStyles.form} onSubmit={submit} noValidate>
        {save.isError && !anyFieldError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
        <ChoiceGroup legend={t('addresses.label')} name="label" value={labelChoice} onChange={setLabelChoice}
          options={['Home', 'Work', 'Other'].map((value) => ({ value, label: labelText(value) }))} />
        {labelChoice === 'Other' && (
          <TextField label={t('addresses.labelName')} maxLength={50} value={otherLabel}
            onChange={(e) => setOtherLabel(e.target.value)} error={labelError} />
        )}
        <AreaPicker value={area} onChange={setArea} error={wardError} language={i18n.language} />
        <TextField label={t('addresses.street')} maxLength={300} value={street}
          onChange={(e) => setStreet(e.target.value)} error={streetError} helper={t('addresses.streetHelper')} />
        <Checkbox label={t('addresses.makeMain')} checked={isDefault} onChange={(e) => setIsDefault(e.target.checked)} />
        <p className={formStyles.helper}>{t('addresses.pinLater')}</p>
        <div className={formStyles.actions}>
          <Button type="submit" disabled={!online || save.isPending}>
            {save.isPending ? t('common.saving') : t('addresses.save')}
          </Button>
          {firstAddress
            ? <Link to="/" replace>{t('addresses.skip')}</Link>
            : <Link to="/account/addresses">{t('common.cancel')}</Link>}
        </div>
      </form>
    </>
  )
}

interface AreaPath {
  provinceId?: number
  districtId?: number
  municipalityId?: number
  wardId?: number
}

/**
 * Province → District → Municipality → Ward, listing only areas with open wards (FR-CUS-003). A level with a
 * single choice is picked automatically.
 */
function AreaPicker({ value, onChange, error, language }: {
  value: AreaPath
  onChange: (value: AreaPath) => void
  error?: string
  language: string
}) {
  const { t } = useTranslation()
  const provinces = useAreas('Province', undefined, language)
  const provinceId = value.provinceId ?? (provinces.data?.length === 1 ? provinces.data[0].id : undefined)
  const districts = useAreas('District', provinceId, language)
  const municipalities = useAreas('Municipality', value.districtId, language)
  const wards = useAreas('Ward', value.municipalityId, language)

  // Auto-pick a level that has exactly one choice, so a single-area launch needs no clicks.
  useEffect(() => {
    if (!value.districtId && districts.data?.length === 1) onChange({ ...value, provinceId, districtId: districts.data[0].id })
    else if (value.districtId && !value.municipalityId && municipalities.data?.length === 1) {
      onChange({ ...value, municipalityId: municipalities.data[0].id })
    }
  }, [value, provinceId, districts.data, municipalities.data, onChange])

  const failed = [provinces, districts, municipalities, wards].find((q) => q.isError)
  if (failed) return <ErrorState error={failed.error} onRetry={() => void failed.refetch()} />

  const number = (n: number) => Intl.NumberFormat(language === 'ne' ? 'ne-NP' : 'en').format(n)
  return (
    <>
      {(provinces.data?.length ?? 0) > 1 && (
        <SelectField label={t('addresses.province')} value={provinceId ?? ''}
          onChange={(e) => onChange({ provinceId: Number(e.target.value) || undefined })}>
          <option value="">{t('addresses.choose')}</option>
          {provinces.data?.map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
        </SelectField>
      )}
      <SelectField label={t('addresses.district')} value={value.districtId ?? ''} disabled={!districts.data}
        onChange={(e) => onChange({ provinceId, districtId: Number(e.target.value) || undefined })}>
        <option value="">{districts.isFetching ? t('state.loading') : t('addresses.choose')}</option>
        {districts.data?.map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
      </SelectField>
      <SelectField label={t('addresses.municipality')} value={value.municipalityId ?? ''} disabled={!municipalities.data}
        onChange={(e) => onChange({ provinceId, districtId: value.districtId, municipalityId: Number(e.target.value) || undefined })}>
        <option value="">{municipalities.isFetching ? t('state.loading') : t('addresses.choose')}</option>
        {municipalities.data?.map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
      </SelectField>
      <SelectField label={t('addresses.ward')} value={value.wardId ?? ''} disabled={!wards.data} error={error}
        onChange={(e) => onChange({ ...value, provinceId, wardId: Number(e.target.value) || undefined })}>
        <option value="">{wards.isFetching ? t('state.loading') : t('addresses.choose')}</option>
        {wards.data?.map((a) => (
          <option key={a.id} value={a.id}>{t('addresses.wardNo', { no: language === 'ne' ? localDigits(a.wardNo ?? 0, 'ne') : number(a.wardNo ?? 0) })}</option>
        ))}
      </SelectField>
    </>
  )
}

function useAreas(level: GeoLevel, parentId: number | undefined, language: string) {
  return useQuery({
    queryKey: ['areas', level, parentId ?? null, language],
    queryFn: async (): Promise<GeoArea[]> => (await accountApi.areas(level, parentId)).items,
    enabled: level === 'Province' || parentId !== undefined,
    staleTime: 10 * 60_000,
  })
}
