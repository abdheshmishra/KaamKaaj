import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { settings } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip } from '../components/Chip'
import { Card } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'

type Area = Schemas['AdminAreaItem']
interface Change { area: Area; enable: boolean }

/** AD-15 areas: districts → municipalities → wards with counts; switch a municipality or a ward on or off. */
export function AreasSettings() {
  const districts = useQuery({ queryKey: ['areas', 'root'], queryFn: () => settings.areas() })
  const [district, setDistrict] = useState<Area | null>(null)
  const [municipality, setMunicipality] = useState<Area | null>(null)
  const [change, setChange] = useState<Change | null>(null)
  const [continuing, setContinuing] = useState<Schemas['AreasDisabled'] | null>(null)
  const queryClient = useQueryClient()

  if (districts.isLoading) return <LoadingState rows={4} />
  if (districts.error || !districts.data) return <ErrorState error={districts.error} onRetry={() => districts.refetch()} />
  if ((districts.data.items?.length ?? 0) === 0) return <EmptyState title="Area data not loaded" message="No districts are in the database yet." />

  return (
    <>
      <p className="muted">Customers can only choose addresses in switched-on wards for new bookings and requests. Bookings already made continue.</p>
      {continuing && (continuing.activeBookingsContinuing ?? 0) > 0 && (
        <Card>
          <p>{continuing.activeBookingsContinuing} active bookings in the switched-off area continue.{' '}
            <Link to={`/bookings?${continuing.bookingsDrillDown?.query ?? ''}`}>Open them in Bookings</Link> to cancel any that shouldn't.</p>
        </Card>
      )}
      <div className={styles.grid2}>
        <Card title="Districts">
          <AreaList items={districts.data.items ?? []} selected={district?.id} onOpen={(a) => { setDistrict(a); setMunicipality(null) }} />
        </Card>
        {district && (
          <Card title={`Municipalities in ${district.name}`}>
            <Children parentType="District" parent={district} selected={municipality?.id} onOpen={setMunicipality} onChange={setChange} />
          </Card>
        )}
      </div>
      {municipality && (
        <Card title={`Wards in ${municipality.name}`}>
          <Children parentType="Municipality" parent={municipality} onChange={setChange} />
        </Card>
      )}
      {change && (
        <SensitiveDialog open title={change.enable ? `Switch on ${change.area.name}` : `Switch off ${change.area.name}`}
          actionLabel={change.enable ? 'Switch on' : 'Switch off'} variant={change.enable ? 'primary' : 'danger'}
          consequence={change.enable
            ? <>Customers can choose addresses in {change.area.name}{change.area.type === 'Municipality' ? ' (all its wards)' : ''} for new bookings and requests.</>
            : <>Customers can't choose addresses in {change.area.name}{change.area.type === 'Municipality' ? ' (all its wards)' : ''} for new bookings or requests. {change.area.openBookings} existing bookings continue and their customers are told so; cancel any in Bookings if needed.</>}
          onClose={() => setChange(null)}
          onConfirm={async (reason, key) => {
            const body = change.area.type === 'Municipality' ? { municipalityId: change.area.id } : { wardIds: [change.area.id!] }
            if (change.enable) {
              const res = await settings.enableAreas(body, reason, key)
              showToast(`${res.enabled} wards switched on`)
            } else {
              const res = await settings.disableAreas(body, reason, key)
              setContinuing(res)
              showToast(`${res.disabled} wards switched off`)
            }
            setChange(null)
            await queryClient.invalidateQueries({ queryKey: ['areas'] })
          }} />
      )}
    </>
  )
}

function Children({ parentType, parent, selected, onOpen, onChange }: {
  parentType: 'District' | 'Municipality'; parent: Area; selected?: number; onOpen?: (a: Area) => void; onChange: (c: Change) => void
}) {
  const result = useQuery({ queryKey: ['areas', parentType, parent.id], queryFn: () => settings.areas(parentType, parent.id) })
  if (result.isLoading) return <LoadingState rows={3} />
  if (result.error || !result.data) return <ErrorState error={result.error} onRetry={() => result.refetch()} />
  if ((result.data.items?.length ?? 0) === 0) return <p className="muted">None.</p>
  return <AreaList items={result.data.items ?? []} selected={selected} onOpen={onOpen} onChange={onChange} />
}

function AreaList({ items, selected, onOpen, onChange }: { items: Area[]; selected?: number; onOpen?: (a: Area) => void; onChange?: (c: Change) => void }) {
  const online = useOnline()
  return (
    <ul className={styles.list}>
      {items.map((a) => {
        const on = a.wardsEnabled ?? 0
        const total = a.wardsTotal ?? 0
        return (
          <li key={a.id} aria-current={selected === a.id ? 'true' : undefined}>
            <span className={styles.stack}>
              {onOpen ? <button type="button" className="link-button" onClick={() => onOpen(a)}><strong>{a.name}</strong></button> : <strong>{a.name}</strong>}
              <span className="muted">
                {a.type !== 'Ward' && `${on} of ${total} wards on`}
                {a.type !== 'District' && `${a.type !== 'Ward' ? ' · ' : ''}${a.approvedProvidersCovering} providers · ${a.openBookings} open bookings`}
              </span>
            </span>
            <span className={styles.toolbar}>
              {a.type === 'Ward' ? <Chip tone={a.isEnabled ? 'success' : 'neutral'}>{a.isEnabled ? 'On' : 'Off'}</Chip> : null}
              {onChange && a.type !== 'District' && on < total &&
                <Button small variant="secondary" disabled={!online} onClick={() => onChange({ area: a, enable: true })}>Switch on</Button>}
              {onChange && a.type !== 'District' && on > 0 &&
                <Button small variant="secondary" disabled={!online} onClick={() => onChange({ area: a, enable: false })}>Switch off</Button>}
            </span>
          </li>
        )
      })}
    </ul>
  )
}
