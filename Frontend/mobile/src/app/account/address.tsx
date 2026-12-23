import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { accountApi, type Address } from '../../api/account'
import { ApiError, newIdempotencyKey } from '../../api/client'
import { addressesKey } from '../../api/queryKeys'
import { bookingDraft, newAddress } from '../../booking/draft'
import { AreaPicker, type AreaPath } from '../../components/AreaPicker'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Checkbox } from '../../components/Checkbox'
import { LocationPin } from '../../components/LocationPin'
import { ChoiceList } from '../../components/Choice'
import { Screen } from '../../components/Screen'
import { SignedInOnly } from '../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../components/States'
import { TextField } from '../../components/TextField'
import { errorText, fieldErrorText } from '../../lib/errorText'
import type { Pin } from '../../lib/maps'
import { useOnline } from '../../lib/useOnline'

const presetLabels = ['Home', 'Work'] as const

/**
 * C-11 add / edit (`?id=` to edit). Opened from a booking (`?from=booking`) it goes back there and that screen selects
 * the new address. Optional map pin from the phone's location (D-020, D-102); the address works without it.
 */
export default function AddressScreen() {
  return <SignedInOnly><AddressLoader /></SignedInOnly>
}

function AddressLoader() {
  const { id } = useLocalSearchParams<{ id?: string }>()
  const existing = useQuery({ queryKey: [...addressesKey, id], queryFn: () => accountApi.address(id!), enabled: !!id })
  if (!id) return <AddressForm />
  if (existing.isError) return <Screen back><ErrorState error={existing.error} onRetry={() => void existing.refetch()} /></Screen>
  if (!existing.data) return <Screen back><LoadingState /></Screen>
  return <AddressForm address={existing.data} />
}

function AddressForm({ address }: { address?: Address }) {
  const { t } = useTranslation()
  const { from } = useLocalSearchParams<{ from?: string }>()
  const queryClient = useQueryClient()
  const online = useOnline()
  const idempotencyKey = useRef(newIdempotencyKey()) // One per screen, reused on retry (NFR-REL-001).
  const initialLabel = address?.label ?? 'Home'
  const preset = presetLabels.find((label) => label === initialLabel)
  const [labelChoice, setLabelChoice] = useState<string>(preset ?? 'Other')
  const [otherLabel, setOtherLabel] = useState(preset ? '' : initialLabel)
  const [area, setArea] = useState<AreaPath>({
    districtId: address?.ward.district.districtId, municipalityId: address?.ward.municipality.municipalityId,
    // From a booking: start with the ward the booking is for (the levels above fill in when there is one choice).
    wardId: address?.ward.wardId ?? (from === 'booking' ? bookingDraft.get()?.wardId : undefined),
  })
  const [street, setStreet] = useState(address?.streetLandmark ?? '')
  const [pin, setPin] = useState<Pin | null>(
    address?.latitude != null && address.longitude != null ? { latitude: address.latitude, longitude: address.longitude } : null)
  const [isDefault, setIsDefault] = useState(address?.isDefault ?? false)
  const [checks, setChecks] = useState<Record<string, string | undefined>>({})
  const label = labelChoice === 'Other' ? otherLabel.trim() : labelChoice
  const labelText = (v: string) => v === 'Home' ? t('addresses.home') : v === 'Work' ? t('addresses.work') : t('addresses.other')

  const save = useMutation({
    mutationFn: () => {
      const input = {
        label, wardId: area.wardId!, streetLandmark: street.trim(), isDefault,
        latitude: pin?.latitude ?? null, longitude: pin?.longitude ?? null,
      }
      return address ? accountApi.updateAddress(address.addressId, input, address.etag) : accountApi.addAddress(input, idempotencyKey.current)
    },
    onSuccess: async (saved) => {
      await queryClient.invalidateQueries({ queryKey: addressesKey })
      if (from === 'booking') newAddress.set(saved.addressId)
      router.back()
    },
  })

  function submit() {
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

  return (
    <Screen back title={address ? t('addresses.editTitle') : t('addresses.addTitle')}
      footer={<Button label={save.isPending ? t('common.saving') : t('addresses.save')} busy={save.isPending} disabled={!online}
        onPress={submit} testID="save-address" />}>
      {save.isError && !wardError && !streetError && !labelError && !pinError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
      <ChoiceList label={t('addresses.label')} value={labelChoice} onChange={setLabelChoice} testID="label"
        options={['Home', 'Work', 'Other'].map((value) => ({ value, label: labelText(value) }))} />
      {labelChoice === 'Other' && (
        <TextField label={t('addresses.labelName')} maxLength={50} value={otherLabel} onChangeText={setOtherLabel} error={labelError} />
      )}
      <AreaPicker value={area} onChange={setArea} error={wardError} />
      <TextField label={t('addresses.street')} maxLength={300} value={street} onChangeText={setStreet} error={streetError}
        helper={t('addresses.streetHelper')} testID="street" />
      <Checkbox label={t('addresses.makeMain')} checked={isDefault} onChange={setIsDefault} />
      <LocationPin value={pin} onChange={setPin} error={pinError} />
    </Screen>
  )
}
