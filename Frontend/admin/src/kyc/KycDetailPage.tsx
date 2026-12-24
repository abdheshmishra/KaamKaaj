import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Fragment, useState } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError, newIdempotencyKey } from '../api/client'
import { kyc, type Reason } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, KycStatusChip } from '../components/Chip'
import { date, dateTime, money, words } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { isConflict, type ReasonOption } from '../components/dialogRules'
import { ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { DocumentViewer } from './DocumentViewer'
import styles from './Kyc.module.css'

type Detail = Schemas['KycDetail']

const typeLabels: Record<string, string> = { Individual: 'Individual worker', Company: 'Company', Member: 'Company member', IdChange: 'ID change' }

const docLabels: Record<string, string> = {
  CitizenshipFront: 'Citizenship certificate — front', CitizenshipBack: 'Citizenship certificate — back',
  NationalIdFront: 'National ID — front', NationalIdBack: 'National ID — back', Selfie: 'Live selfie',
  CompanyRegistration: 'Registration certificate', PanVatCertificate: 'PAN/VAT certificate', AuthorityLetter: 'Authority letter',
  SkillCertificate: 'Skill certificate', PastWorkPhoto: 'Past work photo',
}

/** Review aids recorded with the application (`POST …/checks`); not rules — the decision stays the reviewer's. */
const checkLabels: Record<string, string> = {
  'doc-type-valid': 'Document type is valid and legible', 'name-dob-match': 'Name and date of birth match the ID',
  'selfie-match': 'Photo matches the selfie', 'age-18': 'Applicant is 18 or older', 'no-duplicate': 'No duplicate account found',
}

const changeReasons: ReasonOption[] = [
  { code: 'document-unreadable', label: 'Document unreadable' },
  { code: 'document-invalid', label: 'Document expired or invalid' },
  { code: 'details-mismatch', label: "Details don't match the document" },
  { code: 'selfie-mismatch', label: "Selfie doesn't match" },
  { code: 'missing-document', label: 'Missing document' },
  { code: 'other', label: 'Other' },
]
const rejectReasons: ReasonOption[] = [
  ...changeReasons.slice(0, 5),
  { code: 'under-18', label: 'Under 18' },
  { code: 'suspected-fraud', label: 'Suspected fraud' },
  { code: 'other', label: 'Other' },
]

type Decision = 'approve' | 'changes' | 'reject' | null

/** AD-03: one application's details and documents, and the decision. */
export default function KycDetailPage() {
  const { id = '' } = useParams()
  const queryClient = useQueryClient()
  const online = useOnline()
  const detail = useQuery({ queryKey: ['kyc-detail', id], queryFn: () => kyc.detail(id) })
  const [decision, setDecision] = useState<Decision>(null)
  const [viewing, setViewing] = useState<Schemas['KycDocumentItem'] | null>(null)
  const [startBusy, setStartBusy] = useState(false)
  const [actionError, setActionError] = useState<unknown>(null)
  const [checkBusy, setCheckBusy] = useState<string | null>(null)

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ['kyc'] })
    await detail.refetch()
  }

  if (detail.isLoading) return <LoadingState rows={12} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const d: Detail = detail.data
  const allowed = new Set(d.allowedActions ?? [])
  const name = d.company?.tradeName || d.company?.legalName || d.applicant?.legalFullName || 'Applicant'
  const missing = d.missingSlots ?? []
  const checks = new Map((d.checks ?? []).map((c) => [c.checkCode, c]))

  async function startReview() {
    setStartBusy(true)
    setActionError(null)
    try {
      await kyc.startReview(id, newIdempotencyKey())
      showToast('Review started — you are the reviewer')
      await refresh()
    } catch (e) {
      setActionError(e)
    } finally {
      setStartBusy(false)
    }
  }

  async function record(code: string, passed: boolean) {
    setCheckBusy(code)
    setActionError(null)
    try {
      await kyc.check(id, { checkCode: code, passed, note: null }, newIdempotencyKey())
      await detail.refetch()
    } catch (e) {
      setActionError(e)
    } finally {
      setCheckBusy(null)
    }
  }

  async function decide(kind: Exclude<Decision, null>, reason: Reason, key: string) {
    if (kind === 'approve') {
      await kyc.approve(id, reason.text, d.etag ?? null, key)
      showToast(`${name} approved`)
    } else if (kind === 'changes') {
      await kyc.requestChanges(id, reason, d.etag ?? null, key)
      showToast('Changes requested — the applicant has been told')
    } else {
      const result = await kyc.reject(id, reason, d.etag ?? null, key)
      showToast(result.reapplyAllowedAfterUtc ? `Rejected — they can re-apply from ${date(result.reapplyAllowedAfterUtc)}` : 'Application rejected')
    }
    await refresh()
  }

  const isCompany = d.type === 'Company'
  const approveConsequence = d.type === 'Member'
    ? <>Approve <strong>{name}</strong> as a company member? They can then be assigned jobs by their company.</>
    : <>Approve <strong>{name}</strong> as {isCompany ? 'a company' : 'an individual worker'}? They will appear in search and can accept jobs.</>

  return (
    <>
      <p><Link to="/kyc">← Verification queue</Link></p>
      <PageHeader title={name} subtitle={
        <span className={styles.headerMeta}>
          <Chip tone="neutral">{typeLabels[d.type ?? ''] ?? d.type}</Chip>
          <KycStatusChip status={d.status} />
          <span>Ref {d.applicationPublicId?.slice(0, 8).toUpperCase()}</span>
          {d.reviewer?.name && <span>· Reviewer: {d.reviewer.name}</span>}
        </span>
      } />

      {(d.rereviewDiff?.length ?? 0) > 0 && (
        <Banner tone={d.type === 'IdChange' ? 'warning' : 'info'}>
          {d.type === 'IdChange' ? 'Provider is not bookable until this re-review is approved.' : 'Provider stays bookable during this re-review.'}
        </Banner>
      )}
      {d.applicant?.under18 && <Banner tone="danger">The applicant is under 18. Approval is not allowed.</Banner>}

      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title={isCompany ? 'Company details' : 'Applicant details'}>
            <dl className={styles.facts}>
              {isCompany && d.company ? <>
                <dt>Legal name</dt><dd>{d.company.legalName ?? '—'}</dd>
                <dt>Trade name</dt><dd>{d.company.tradeName ?? '—'}</dd>
                <dt>Registration no.</dt><dd>{d.company.registrationNo ?? '—'}</dd>
                <dt>PAN/VAT no.</dt><dd>{d.company.panVatNo ?? '—'}</dd>
                <dt>Office address</dt><dd>{d.company.officeAddressText ?? '—'}</dd>
                <dt>Contact</dt><dd>{d.company.contactPhone ?? '—'}{d.company.email ? ` · ${d.company.email}` : ''}</dd>
                <dt>Representative</dt><dd>{d.company.representativeTitle ?? '—'}</dd>
              </> : null}
              {d.applicant ? <>
                <dt>Full name</dt><dd>{d.applicant.legalFullName ?? '—'}</dd>
                <dt>Date of birth</dt><dd>{date(d.applicant.dateOfBirth)}{d.applicant.age != null && <> · {d.applicant.age} years {d.applicant.under18 && <Chip tone="danger">Under 18</Chip>}</>}</dd>
                <dt>Address</dt><dd>{d.applicant.addressText ?? '—'}</dd>
                <dt>Phone</dt><dd>{d.applicant.phoneMasked ?? '—'} {d.applicant.phoneVerified && <Chip tone="success">Phone verified</Chip>}</dd>
                <dt>Emergency contact</dt><dd>{d.applicant.emergencyContactPhoneMasked ?? '—'}</dd>
              </> : null}
            </dl>
            {(d.rereviewDiff?.length ?? 0) > 0 && (
              <>
                <h3 style={{ marginTop: 16 }}>Changed in this re-review</h3>
                <dl className={styles.facts}>
                  {d.rereviewDiff!.map((c) => (
                    <Fragment key={c.field}><dt>{words(c.field)}</dt><dd><span className={styles.changed}>{c.to ?? '—'}</span> <span className="muted">(changed from {c.from ?? '—'})</span></dd></Fragment>
                  ))}
                </dl>
              </>
            )}
          </Card>

          <Card title="Documents">
            <div className={styles.docs}>
              {(d.documents ?? []).map((doc) => (
                <div key={doc.fileId} className={styles.doc}>
                  <div>
                    <strong>{docLabels[doc.documentType ?? ''] ?? words(doc.documentType)}</strong>
                    <span>Uploaded {date(doc.uploadedAtUtc)} · {doc.contentType?.split('/')[1]?.toUpperCase()} · {Math.max(1, Math.round((doc.sizeBytes ?? 0) / 1024))} KB</span>
                  </div>
                  <Button small variant="secondary" disabled={!online} onClick={() => setViewing(doc)}>View</Button>
                </div>
              ))}
              {missing.map((slot) => (
                <div key={slot} className={`${styles.doc} ${styles.missing}`}>
                  <div><strong>{docLabels[slot] ?? words(slot)}</strong><span>Not uploaded</span></div>
                </div>
              ))}
              {(d.documents?.length ?? 0) === 0 && missing.length === 0 && <p className="muted">No documents.</p>}
            </div>
          </Card>

          {((d.services?.length ?? 0) > 0 || (d.serviceAreas?.length ?? 0) > 0) && (
            <Card title="Services & areas">
              {(d.services ?? []).map((s) => (
                <p key={s.service} className={styles.doc} style={{ margin: '0 0 8px' }}>
                  <span><strong>{s.service}</strong></span>
                  <span className="num">{s.rate == null ? <span className="muted">By quotation</span> : <>{money(s.rate)}{s.minPrice != null && s.maxPrice != null && <span className="muted"> (allowed {money(s.minPrice)}–{money(s.maxPrice)})</span>}</>}
                    {s.rate != null && s.minPrice != null && s.maxPrice != null && (s.rate < s.minPrice || s.rate > s.maxPrice) && <> <Chip tone="warning">Out of range</Chip></>}</span>
                </p>
              ))}
              {(d.serviceAreas?.length ?? 0) > 0 && <p className="muted">Areas: {d.serviceAreas!.join(', ')}</p>}
              {(d.skillBadges?.length ?? 0) > 0 && <p>Badges: {d.skillBadges!.map((b) => <Chip key={b} tone="success">{words(b)}</Chip>)}</p>}
            </Card>
          )}
        </div>

        <aside className={styles.side}>
          <Card title="Decision">
            <ul className={styles.checklist}>
              {Object.entries(checkLabels).map(([code, label]) => {
                const recorded = checks.get(code)
                return (
                  <li key={code}>
                    <span>{label}</span>
                    {recorded
                      ? <Chip tone={recorded.passed ? 'success' : 'danger'}>{recorded.passed ? 'Yes' : 'No'}</Chip>
                      : allowed.has('recordCheck')
                        ? <span style={{ display: 'flex', gap: 4 }}>
                            <Button small variant="secondary" busy={checkBusy === code} disabled={!online} onClick={() => record(code, true)}>Yes</Button>
                            <Button small variant="ghost" disabled={!online || checkBusy === code} onClick={() => record(code, false)}>No</Button>
                          </span>
                        : <span className="muted">—</span>}
                  </li>
                )
              })}
            </ul>
            <div className={styles.decisionButtons}>
              {allowed.has('startReview') && <Button busy={startBusy} disabled={!online} onClick={startReview}>Start review</Button>}
              {allowed.has('approve') && (
                <Button disabled={!online || missing.length > 0 || !!d.applicant?.under18} onClick={() => setDecision('approve')}>Approve application</Button>
              )}
              {allowed.has('approve') && missing.length > 0 && <small className="muted">Missing: {missing.map((m) => docLabels[m] ?? words(m)).join(', ')}</small>}
              {allowed.has('requestChanges') && <Button variant="secondary" disabled={!online} onClick={() => setDecision('changes')}>Request changes</Button>}
              {allowed.has('reject') && <Button variant="danger" disabled={!online} onClick={() => setDecision('reject')}>Reject</Button>}
              {allowed.size === 0 && <p className="muted">No decision is open for this application.</p>}
              {!online && <small className="muted">Needs a connection.</small>}
            </div>
            {isConflict(actionError)
              ? <Banner tone="warning">This application was updated by someone else. <Button small variant="secondary" onClick={() => { setActionError(null); void detail.refetch() }}>Reload</Button></Banner>
              : <InlineError error={actionError instanceof ApiError ? actionError : null} />}
          </Card>
          <Card title="History">
            <ol className={styles.timeline}>
              {(d.history ?? []).map((h, i) => <li key={i}>{words(h.status)}<span>{dateTime(h.atUtc)}</span></li>)}
            </ol>
          </Card>
        </aside>
      </div>

      <SensitiveDialog open={decision === 'approve'} title="Approve application" consequence={approveConsequence}
        actionLabel="Approve application" reasonRequired={false} textLabel="Note" minText={0}
        onConfirm={(reason, key) => decide('approve', reason, key)} onClose={() => setDecision(null)} onReload={() => detail.refetch()} />
      <SensitiveDialog open={decision === 'changes'} title="Request changes" reasons={changeReasons}
        consequence={<>The application goes back to <strong>{name}</strong> with your message. They can fix it and send it again.</>}
        actionLabel="Request changes" textLabel="Message to the applicant" textHint="The applicant will see this message."
        onConfirm={(reason, key) => decide('changes', reason, key)} onClose={() => setDecision(null)} onReload={() => detail.refetch()} />
      <SensitiveDialog open={decision === 'reject'} title="Reject application" variant="danger" reasons={rejectReasons}
        consequence={<>Reject <strong>{name}</strong>? They can apply again only after the waiting period (30 days unless changed in settings).</>}
        actionLabel="Reject application" textLabel="Message to the applicant" textHint="The applicant will see this message."
        onConfirm={(reason, key) => decide('reject', reason, key)} onClose={() => setDecision(null)} onReload={() => detail.refetch()} />
      {viewing && (
        <DocumentViewer fileId={viewing.fileId!} contentType={viewing.contentType}
          title={docLabels[viewing.documentType ?? ''] ?? words(viewing.documentType)} onClose={() => setViewing(null)} />
      )}
    </>
  )
}
