import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { accountApi, type Address } from '../../api/account'
import { addressesKey } from '../../api/queryKeys'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Screen } from '../../components/Screen'
import { SignedInOnly } from '../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { localDigits } from '../../i18n'
import { errorText } from '../../lib/errorText'
import { useOnline } from '../../lib/useOnline'
import { space } from '../../theme'

/** C-11 list: saved addresses with edit and delete (delete asks first; it can't be undone). */
export default function AddressesScreen() {
  return <SignedInOnly><Addresses /></SignedInOnly>
}

function Addresses() {
  const { t } = useTranslation()
  const online = useOnline()
  const addresses = useQuery({ queryKey: addressesKey, queryFn: accountApi.addresses })
  const [notice, setNotice] = useState<string | null>(null)
  return (
    <Screen back title={t('addresses.title')} onRefresh={() => void addresses.refetch()} refreshing={addresses.isRefetching}
      footer={online && addresses.data?.items.length ? (
        <Button variant="secondary" label={t('addresses.add')} onPress={() => router.push('/account/address')} testID="add-address" />
      ) : undefined}>
      {notice && <Banner tone="success">{notice}</Banner>}
      {addresses.isPending ? <LoadingState />
        : addresses.isError ? <ErrorState error={addresses.error} onRetry={() => void addresses.refetch()} />
        : addresses.data.items.length === 0
          ? <EmptyState message={t('addresses.empty')} action={{ label: t('addresses.add'), onPress: () => router.push('/account/address') }} />
          : addresses.data.items.map((a) => (
            <AddressCard key={a.addressId} address={a} online={online} onDeleted={() => setNotice(t('addresses.deleted'))} />
          ))}
    </Screen>
  )
}

function AddressCard({ address, online, onDeleted }: { address: Address; online: boolean; onDeleted: () => void }) {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)
  const remove = useMutation({
    mutationFn: () => accountApi.deleteAddress(address.addressId),
    onSuccess: async () => {
      onDeleted()
      await queryClient.invalidateQueries({ queryKey: addressesKey })
    },
  })
  const ward = address.ward
  return (
    <Card>
      <AppText variant="bodyStrong">{address.label}{address.isDefault ? ` · ${t('addresses.main')}` : ''}</AppText>
      <AppText>{address.streetLandmark}</AppText>
      <AppText variant="small" tone="muted">
        {t('addresses.area', { municipality: ward.municipality.name, ward: localDigits(ward.wardNo, i18n.language), district: ward.district.name })}
      </AppText>
      {!ward.isEnabled && <AppText variant="small" tone="warning">{t('addresses.notServed')}</AppText>}
      {remove.isError && <Banner tone="danger">{errorText(t, remove.error)}</Banner>}
      {confirming ? (
        <ConfirmBox danger message={t('addresses.confirmDelete', { label: address.label })} confirmLabel={t('common.delete')}
          busy={remove.isPending} onConfirm={() => remove.mutate()} onCancel={() => { setConfirming(false); remove.reset() }} />
      ) : (
        <View style={{ flexDirection: 'row', gap: space[2] }}>
          <View style={{ flex: 1 }}>
            <Button variant="secondary" label={t('common.edit')} onPress={() => router.push(`/account/address?id=${address.addressId}`)} />
          </View>
          <View style={{ flex: 1 }}>
            <Button variant="secondary" label={t('common.delete')} disabled={!online} onPress={() => setConfirming(true)} />
          </View>
        </View>
      )}
    </Card>
  )
}
