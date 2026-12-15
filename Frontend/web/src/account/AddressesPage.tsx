import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router'
import { accountApi, type Address } from '../api/account'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { Banner } from '../components/Form'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { localDigits } from '../i18n'
import styles from './Account.module.css'
import { addressesKey } from './queryKeys'


/** C-11 list: saved addresses with edit and delete (delete asks first; it can't be undone). */
export function AddressesPage() {
  const { t } = useTranslation()
  const location = useLocation()
  const online = useOnline()
  const addresses = useQuery({ queryKey: addressesKey, queryFn: accountApi.addresses })
  const [notice, setNotice] = useState<string | null>(
    (location.state as { saved?: boolean } | null)?.saved ? t('addresses.saved') : null)

  return (
    <>
      <div className={styles.titleRow}>
        <h1>{t('addresses.title')}</h1>
        {online && <Link className={buttonClass('secondary')} to="/account/addresses/new">{t('addresses.add')}</Link>}
      </div>
      {notice && <Banner tone="success">{notice}</Banner>}
      {addresses.isPending ? <LoadingState /> : addresses.isError
        ? <ErrorState error={addresses.error} onRetry={() => void addresses.refetch()} />
        : addresses.data.items.length === 0
          ? <EmptyState message={t('addresses.empty')}
              action={<Link className={buttonClass()} to="/account/addresses/new">{t('addresses.add')}</Link>} />
          : (
            <ul className={styles.list} style={{ marginTop: 'var(--space-4)' }}>
              {addresses.data.items.map((address) => (
                <AddressCard key={address.addressId} address={address} online={online}
                  onDeleted={() => setNotice(t('addresses.deleted'))} />
              ))}
            </ul>
          )}
    </>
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
    <li className={styles.card}>
      <div className={styles.row}>
        <div>
          <p className={styles.name} style={{ font: 'var(--font-body-strong)' }}>
            {address.label}{address.isDefault && <span className={styles.muted}> · {t('addresses.main')}</span>}
          </p>
          <p>{address.streetLandmark}</p>
          <p className={styles.muted}>
            {t('addresses.area', {
              municipality: ward.municipality.name, ward: localDigits(ward.wardNo, i18n.language),
              district: ward.district.name,
            })}
          </p>
          {!ward.isEnabled && <span className={`${styles.chip} ${styles.restricted}`}>{t('addresses.notServed')}</span>}
        </div>
        {!confirming && (
          <div className={styles.rowActions}>
            <Link className={buttonClass('secondary')} to={`/account/addresses/${address.addressId}/edit`}
              aria-label={t('addresses.editNamed', { label: address.label })}>{t('common.edit')}</Link>
            <Button variant="secondary" disabled={!online} onClick={() => setConfirming(true)}
              aria-label={t('addresses.deleteNamed', { label: address.label })}>{t('common.delete')}</Button>
          </div>
        )}
      </div>
      {confirming && (
        <div role="group" aria-label={t('addresses.confirmDelete', { label: address.label })}
          style={{ marginTop: 'var(--space-3)' }}>
          <p>{t('addresses.confirmDelete', { label: address.label })}</p>
          {remove.isError && <Banner tone="danger">{errorText(t, remove.error)}</Banner>}
          <div className={styles.rowActions}>
            <Button disabled={remove.isPending || !online} onClick={() => remove.mutate()}>
              {remove.isPending ? t('common.deleting') : t('common.delete')}
            </Button>
            <Button variant="secondary" onClick={() => { setConfirming(false); remove.reset() }}>{t('common.keep')}</Button>
          </div>
        </div>
      )}
    </li>
  )
}
