import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { staff } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { SelectField, TextField } from '../components/Field'
import { dateTime } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { isNepalMobile, roleLabels } from './labels'

type Permission = Schemas['PermissionItem']
type Detail = Schemas['StaffDetail']

/** AD-16: add a staff member, or change one's details and permissions; deactivate, reactivate or send a new password link. */
export default function StaffDetailPage() {
  const { id = 'new' } = useParams()
  const isNew = id === 'new'
  const catalogue = useQuery({ queryKey: ['permissions'], queryFn: staff.permissions, staleTime: 10 * 60_000 })
  const detail = useQuery({ queryKey: ['staff-member', id], queryFn: () => staff.detail(id), enabled: !isNew })
  if (catalogue.isLoading || (!isNew && detail.isLoading)) return <LoadingState rows={8} />
  if (catalogue.error || !catalogue.data) return <ErrorState error={catalogue.error} onRetry={() => catalogue.refetch()} />
  if (!isNew && (detail.error || !detail.data)) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  return <StaffForm key={detail.data?.etag ?? 'new'} member={detail.data ?? null} permissions={catalogue.data.items ?? []} onReload={() => detail.refetch()} />
}

function StaffForm({ member, permissions, onReload }: { member: Detail | null; permissions: Permission[]; onReload: () => Promise<unknown> }) {
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [name, setName] = useState(member?.name ?? '')
  const [email, setEmail] = useState(member?.email ?? '')
  const [phone, setPhone] = useState(member?.phoneNumber ?? '')
  const [role, setRole] = useState(member?.role ?? 'Admin')
  const [chosen, setChosen] = useState<Set<string>>(new Set(member?.permissions ?? []))
  const [confirming, setConfirming] = useState<'save' | 'deactivate' | 'reactivate' | 'reset' | null>(null)

  const isMe = !!member?.isMe
  const editable = !isMe && online
  const supportCodes = permissions.filter((p) => p.role === 'SupportAgent').map((p) => p.code!)
  const adminPermissions = permissions.filter((p) => p.role !== 'SupportAgent')
  const effective = role === 'SupportAgent' ? new Set(supportCodes) : chosen
  const groups = [...new Set(adminPermissions.map((p) => p.group ?? 'Other'))]

  const nameOk = name.trim().length >= 2 && name.trim().length <= 150
  const emailOk = !!member || /^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email.trim())
  const phoneOk = isNepalMobile(phone)
  const permsOk = role === 'SupportAgent' || [...chosen].some((c) => !supportCodes.includes(c))
  const before = new Set(member?.permissions ?? [])
  const added = [...effective].filter((c) => !before.has(c))
  const removed = [...before].filter((c) => !effective.has(c))
  const changed = !member || name.trim() !== (member.name ?? '') || phone.trim() !== (member.phoneNumber ?? '') || added.length > 0 || removed.length > 0
  const ready = nameOk && emailOk && phoneOk && permsOk && changed

  function toggle(code: string, on: boolean) {
    const next = new Set(chosen)
    if (on) next.add(code); else next.delete(code)
    setChosen(next)
  }

  async function refreshAll(message: string) {
    showToast(message)
    setConfirming(null)
    await queryClient.invalidateQueries({ queryKey: ['staff'] })
    await onReload()
  }

  const describe = (code: string) => permissions.find((p) => p.code === code)?.description ?? code

  return (
    <>
      <p><Link to="/staff">← Staff</Link></p>
      <PageHeader title={member ? member.name ?? 'Staff member' : 'Add staff member'} subtitle={member ? (
        <span className={styles.headerMeta}>
          <StatusChip status={member.status} /><span>{roleLabels[member.role ?? ''] ?? member.role} · last sign-in {dateTime(member.lastLoginAtUtc)}</span>
          {member.passwordSetupPending && <Chip tone="warning">Password not set</Chip>}
        </span>) : 'They get an email link to set a password. The link lasts a limited time.'}
        actions={member && !isMe ? (
          <div className={styles.toolbar}>
            {member.status === 'Active' && <Button variant="secondary" disabled={!online} onClick={() => setConfirming('reset')}>Send password link</Button>}
            {member.status === 'Active'
              ? <Button variant="danger" disabled={!online} onClick={() => setConfirming('deactivate')}>Deactivate</Button>
              : <Button disabled={!online} onClick={() => setConfirming('reactivate')}>Reactivate</Button>}
          </div>) : undefined} />
      {isMe && <Banner>This is your own account. Another admin has to change it.</Banner>}
      {member && (member.openAssignedCases ?? 0) > 0 && <Banner tone="warning">{member.openAssignedCases} open cases are assigned to {member.name}.</Banner>}

      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title="Details">
            <div className={styles.grid2}>
              <TextField label="Full name" value={name} maxLength={150} disabled={!editable} onChange={(e) => setName(e.target.value)}
                error={name && !nameOk ? 'Write 2 to 150 characters.' : undefined} />
              <TextField label="Email" type="email" value={email} disabled={!!member || !online} onChange={(e) => setEmail(e.target.value)}
                hint={member ? "Email can't be changed." : 'Used to sign in.'} error={!member && email && !emailOk ? 'Enter a valid email.' : undefined} />
              <TextField label="Mobile number" inputMode="tel" value={phone} disabled={!editable} onChange={(e) => setPhone(e.target.value)}
                hint="Nepal mobile number, for sign-in codes." error={phone && !phoneOk ? 'Enter a Nepal mobile number, e.g. 98XXXXXXXX.' : undefined} />
              <SelectField label="Role" value={role} disabled={!!member || !online} onChange={(e) => setRole(e.target.value)}
                hint={member ? "Role can't be changed." : undefined}>
                <option value="Admin">Admin</option><option value="SupportAgent">Support agent</option>
              </SelectField>
            </div>
          </Card>
          <Card title="Permissions">
            {role === 'SupportAgent' ? (
              <>
                <p>Support agents always have exactly these:</p>
                <ul>{supportCodes.map((c) => <li key={c}>{describe(c)}</li>)}</ul>
              </>
            ) : (
              <>
                {groups.map((g) => (
                  <fieldset key={g} className={styles.statusSet} disabled={!editable}>
                    <legend>{g}</legend>
                    {adminPermissions.filter((p) => (p.group ?? 'Other') === g).map((p) => (
                      <label key={p.code} className={styles.check}>
                        <input type="checkbox" checked={chosen.has(p.code!)} onChange={(e) => toggle(p.code!, e.target.checked)} />
                        <span>{p.description} <code className="muted">{p.code}</code></span>
                      </label>
                    ))}
                  </fieldset>
                ))}
                {!permsOk && <p className={styles.filterError} role="alert">Choose at least one permission.</p>}
              </>
            )}
            {!isMe && <div className={styles.toolbar}><Button disabled={!editable || !ready} onClick={() => setConfirming('save')}>{member ? 'Save changes' : 'Add staff member'}</Button></div>}
          </Card>
        </div>
        {member && (
          <aside className={styles.side}>
            <Card title="Sign-in">
              <dl className={styles.facts}>
                <dt>Last sign-in</dt><dd>{dateTime(member.lastLoginAtUtc)}</dd>
                <dt>Failed tries</dt><dd>{member.failedLoginCount}</dd>
                {member.lockedUntilUtc && <><dt>Locked until</dt><dd>{dateTime(member.lockedUntilUtc)}</dd></>}
              </dl>
            </Card>
            <Card title="Permission history">
              {(member.permissionHistory?.length ?? 0) === 0 ? <p className="muted">No changes.</p> : (
                <ol className={styles.timeline}>
                  {member.permissionHistory!.map((h, i) => (
                    <li key={i}><strong>{describe(h.code ?? '')}</strong>
                      <span className="muted"> · given {dateTime(h.grantedAtUtc)}{h.grantedBy ? ` by ${h.grantedBy}` : ''}
                        {h.revokedAtUtc ? ` · removed ${dateTime(h.revokedAtUtc)}${h.revokedBy ? ` by ${h.revokedBy}` : ''}` : ''}</span></li>
                  ))}
                </ol>
              )}
            </Card>
          </aside>
        )}
      </div>

      <SensitiveDialog open={confirming === 'save'} title={member ? `Save changes to ${member.name}` : 'Add staff member'} actionLabel={member ? 'Save changes' : 'Add and send link'}
        consequence={<>
          {member ? <>Changes to {member.name}'s account.</> : <>{name.trim()} ({roleLabels[role]}) gets a link at {email.trim()} to set a password.</>}
          {added.length > 0 && <><br />Given: {added.map(describe).join(', ')}</>}
          {removed.length > 0 && <><br />Removed: {removed.map(describe).join(', ')}</>}
          {member && removed.length > 0 && <><br />Removed permissions stop working on their next request.</>}
        </>}
        onClose={() => setConfirming(null)} onReload={onReload}
        onConfirm={async (reason, key) => {
          const perms = [...effective]
          if (member) {
            await staff.update(member.userPublicId!, { fullName: name.trim(), phoneNumber: phone.trim(), permissions: perms, reason }, member.etag ?? null, key)
            await refreshAll('Staff member saved')
          } else {
            const created = await staff.create({ fullName: name.trim(), email: email.trim(), phoneNumber: phone.trim(), role, permissions: perms, reason }, key)
            showToast(`Added · set-up link sent to ${created.setupLinkSentTo}`)
            await queryClient.invalidateQueries({ queryKey: ['staff'] })
            navigate(`/staff/${created.staff?.userPublicId}`, { replace: true })
          }
        }} />

      {member && (
        <>
          <SensitiveDialog open={confirming === 'deactivate'} title={`Deactivate ${member.name}`} actionLabel="Deactivate" variant="danger"
            consequence={<>{member.name} is signed out everywhere and can't sign in.{(member.openAssignedCases ?? 0) > 0 ? ` Their ${member.openAssignedCases} open cases must be given to someone else.` : ''} Their past actions stay in the audit log.</>}
            onClose={() => setConfirming(null)} onReload={onReload}
            onConfirm={async (reason, key) => {
              const res = await staff.deactivate(member.userPublicId!, reason, member.etag ?? null, key)
              await refreshAll(res.openCasesNeedingReassignment ? `Deactivated · ${res.openCasesNeedingReassignment} cases need a new owner` : 'Deactivated')
            }} />
          <SensitiveDialog open={confirming === 'reactivate'} title={`Reactivate ${member.name}`} actionLabel="Reactivate"
            consequence={<>{member.name} gets a new link to set a password. Their permissions are as before.</>}
            onClose={() => setConfirming(null)} onReload={onReload}
            onConfirm={async (reason, key) => {
              const res = await staff.reactivate(member.userPublicId!, reason, member.etag ?? null, key)
              await refreshAll(`Reactivated · link sent to ${res.setupLinkSentTo}`)
            }} />
          <SensitiveDialog open={confirming === 'reset'} title={`New password link for ${member.name}`} actionLabel="Send link"
            consequence={<>{member.name} is signed out everywhere and gets an email link to set a new password. They must set it before using the admin site again.</>}
            onClose={() => setConfirming(null)} onReload={onReload}
            onConfirm={async (reason, key) => {
              const res = await staff.resetPassword(member.userPublicId!, reason, key)
              await refreshAll(`Link sent to ${res.resetLinkSentTo} · ${res.sessionsEnded} sessions ended`)
            }} />
        </>
      )}
    </>
  )
}
