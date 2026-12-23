import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { accountApi, type Address } from '../api/account'
import { ApiError, newIdempotencyKey } from '../api/client'
import { Button } from '../components/Button'
import { Banner, Checkbox, ChoiceGroup, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText, fieldErrorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { PinPicker } from '../maps/PinPicker'
import type { Pin } from '../maps/PinMap'
import { AreaPicker, type AreaPath } from './AreaPicker'
import { addressesKey } from './queryKeys'

const presetLabels = ['Home', 'Work'] as const

/** C-11 add / edit, with an optional map pin (D-020, D-102); the address works without it. */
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
  const state = location.state as { firstAddress?: boolean; returnTo?: string } | null
  const firstAddress = state?.firstAddress === true
  // Only an in-app path is followed back (the booking form passes its own address).
  const returnTo = state?.returnTo?.startsWith('/') && !state.returnTo.startsWith('//') ? state.returnTo : undefined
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
  const [pin, setPin] = useState<Pin | null>(
    address?.latitude != null && address.longitude != null ? { latitude: address.latitude, longitude: address.longitude } : null)
  const [isDefault, setIsDefault] = useState(address?.isDefault ?? firstAddress)
  const [checks, setChecks] = useState<Record<string, string | undefined>>({})

  const label = labelChoice === 'Other' ? otherLabel.trim() : labelChoice
  const labelText = (value: string) => value === 'Home' ? t('addresses.home') : value === 'Work' ? t('addresses.work')
    : t('addresses.other')

  const save = useMutation({
    mutationFn: () => {
      const input = {
        label, wardId: area.wardId!, streetLandmark: street.trim(), isDefault,
        latitude: pin?.latitude ?? null, longitude: pin?.longitude ?? null,
      }
      return address
        ? accountApi.updateAddress(address.addressId, input, address.etag)
        : accountApi.addAddress(input, idempotencyKey.current)
    },
    onSuccess: async (saved) => {
      await queryClient.invalidateQueries({ queryKey: addressesKey })
      if (returnTo) {
        void navigate(returnTo, { replace: true, state: { addressId: saved.addressId } })
        return
      }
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
  const pinError = fieldErrorText(t, save.error, 'latitude') ?? fieldErrorText(t, save.error, 'longitude')
  const anyFieldError = wardError || streetError || labelError || pinError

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
        <PinPicker value={pin} onChange={setPin} error={pinError} />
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
