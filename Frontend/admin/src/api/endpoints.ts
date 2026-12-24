import { api, apiFile, apiWithEtag, query } from './client'
import type { Schemas } from './types'

type S = Schemas

/** Same device id for the whole browser, so the API can list and end this session (A-05). */
function deviceId(): string {
  const key = 'wm.admin.device'
  try {
    let id = localStorage.getItem(key)
    if (!id) {
      id = crypto.randomUUID()
      localStorage.setItem(key, id)
    }
    return id
  } catch {
    return crypto.randomUUID()
  }
}

export interface Reason { code?: string | null; text: string }

export const auth = {
  staffLogin: (email: string, password: string) =>
    api<S['StaffChallengeResponse']>('/auth/staff/login', { method: 'POST', auth: false, body: { email, password } }),
  verify: (challengeId: string, code: string) =>
    api<S['TokenBundle']>('/auth/verify-otp', {
      method: 'POST', auth: false,
      body: { purpose: 'StaffLogin', challengeId, code, app: 'AdminWeb', deviceName: 'Admin website', platform: 'web', deviceId: deviceId() },
    }),
  resend: (challengeId: string) =>
    api<S['SendOtpResponse']>('/auth/send-otp', { method: 'POST', auth: false, body: { purpose: 'StaffLogin', challengeId, deviceId: deviceId() } }),
  checkLink: (token: string) => api<S['PasswordLinkInfo']>(`/auth/staff/password-links/${encodeURIComponent(token)}`, { auth: false }),
  setPassword: (token: string, newPassword: string) =>
    api<void>('/auth/staff/password', { method: 'POST', auth: false, body: { token, newPassword } }),
  me: () => api<S['MeResponse']>('/auth/me'),
  logout: () => api<void>('/auth/logout', { method: 'POST' }),
}

export const dashboard = {
  get: (from?: string, to?: string) => api<S['DashboardView']>(`/admin/dashboard${query({ from, to })}`),
}

export interface KycFilters {
  type?: string
  status?: string[]
  from?: string
  to?: string
  rereview?: boolean
  idChanged?: boolean
  newestFirst?: boolean
  page: number
  pageSize: number
}

export const kyc = {
  list: (f: KycFilters) => api<S['KycQueue']>(`/admin/kyc-applications${query({
    type: f.type, status: f.status?.join(","), from: f.from, to: f.to, rereview: f.rereview || undefined,
    idChanged: f.idChanged || undefined, page: f.page, pageSize: f.pageSize,
    sort: f.newestFirst ? 'submittedAtUtc:desc' : undefined,
  })}`),
  search: (q: string, f: KycFilters) => api<S['KycQueue']>('/admin/kyc-applications/search', {
    method: 'POST', body: { q, filters: { type: f.type ? [f.type] : [], status: f.status ?? [] }, page: f.page, pageSize: f.pageSize },
  }),
  detail: (id: string) => api<S['KycDetail']>(`/admin/kyc-applications/${id}`),
  startReview: (id: string, key: string) =>
    api<S['StartReviewResult']>(`/admin/kyc-applications/${id}/start-review`, { method: 'POST', idempotencyKey: key }),
  check: (id: string, body: S['CheckRequest'], key: string) =>
    api<S['CheckResult']>(`/admin/kyc-applications/${id}/checks`, { method: 'POST', body, idempotencyKey: key }),
  approve: (id: string, note: string, etag: string | null, key: string) =>
    api<S['ApproveResult']>(`/admin/kyc-applications/${id}/approve`, { method: 'POST', body: { note }, ifMatch: etag, idempotencyKey: key }),
  reject: (id: string, reason: Reason, etag: string | null, key: string) =>
    api<S['DecisionResult']>(`/admin/kyc-applications/${id}/reject`, { method: 'POST', body: { reason }, ifMatch: etag, idempotencyKey: key }),
  requestChanges: (id: string, reason: Reason, etag: string | null, key: string) =>
    api<S['DecisionResult']>(`/admin/kyc-applications/${id}/request-changes`, { method: 'POST', body: { reason }, ifMatch: etag, idempotencyKey: key }),
  viewLink: (fileId: string) => api<S['FileLink']>(`/files/${fileId}/view-link`),
}

export const catalog = {
  categories: () => apiWithEtag<S['AdminCategoryList']>('/admin/catalog/categories'),
  createCategory: (body: S['CategoryInput'], key: string) =>
    api<S['AdminCategory']>('/admin/catalog/categories', { method: 'POST', body, idempotencyKey: key }),
  updateCategory: (id: string, body: S['CategoryInput'], etag: string | null) =>
    api<S['AdminCategory']>(`/admin/catalog/categories/${id}`, { method: 'PUT', body, ifMatch: etag }),
  reorderCategories: (orderedIds: string[], etag: string | null) =>
    api<S['AdminCategoryList']>('/admin/catalog/categories/order', { method: 'PUT', body: { orderedIds }, ifMatch: etag }),
  setCategoryActive: (id: string, active: boolean, reason: Reason, etag: string | null, key: string) =>
    api<S['StateResult']>(`/admin/catalog/categories/${id}/${active ? 'activate' : 'deactivate'}`,
      { method: 'POST', body: { reason }, ifMatch: etag, idempotencyKey: key }),
  services: (categoryId?: string, status?: string, name?: string) =>
    apiWithEtag<S['AdminServiceList']>(`/admin/catalog/services${query({ categoryId, status, name })}`),
  service: (id: string) => api<S['AdminServiceDetail']>(`/admin/catalog/services/${id}`),
  createService: (body: S['ServiceInput'], key: string) =>
    api<S['AdminServiceDetail']>('/admin/catalog/services', { method: 'POST', body, idempotencyKey: key }),
  updateService: (id: string, body: S['ServiceInput'], etag: string | null) =>
    api<S['AdminServiceDetail']>(`/admin/catalog/services/${id}`, { method: 'PUT', body, ifMatch: etag }),
  reorderServices: (categoryId: string, orderedIds: string[], etag: string | null) =>
    api<S['AdminServiceList']>('/admin/catalog/services/order', { method: 'PUT', body: { categoryId, orderedIds }, ifMatch: etag }),
  setServiceActive: (id: string, active: boolean, reason: Reason, etag: string | null, key: string) =>
    api<S['StateResult']>(`/admin/catalog/services/${id}/${active ? 'activate' : 'deactivate'}`,
      { method: 'POST', body: { reason }, ifMatch: etag, idempotencyKey: key }),
}

export const pricing = {
  rules: () => api<S['PricingRuleList']>('/admin/pricing-rules'),
  preview: (serviceId: string, minPrice: number | null, maxPrice: number | null) =>
    api<S['PricePreview']>(`/admin/pricing-rules/${serviceId}/preview`, { method: 'POST', body: { minPrice, maxPrice } }),
  update: (serviceId: string, body: S['PricingUpdateRequest'], etag: string | null, key: string) =>
    api<S['PricingUpdateResult']>(`/admin/pricing-rules/${serviceId}`, { method: 'PUT', body, ifMatch: etag, idempotencyKey: key }),
  commission: () => api<S['CommissionList']>('/admin/commission-rules'),
  history: (categoryId: string) => api<S['CommissionHistory']>(`/admin/commission-rules/${categoryId}/history`),
  changeCommission: (categoryId: string, commissionPercent: number, reason: Reason, etag: string | null, key: string) =>
    api<S['CommissionChangeResult']>('/admin/commission-rules', {
      method: 'POST', body: { categoryId, commissionPercent, reason }, idempotencyKey: key,
      ...(etag ? { ifMatch: etag } : { headers: { 'If-None-Match': '*' } }),
    }),
}

// ---------- step 10.7: people, bookings, cases, trust, support ----------

type Etag = string | null
const post = <T,>(path: string, body: unknown, key: string, etag?: Etag) =>
  api<T>(path, { method: 'POST', body, idempotencyKey: key, ...(etag ? { ifMatch: etag } : {}) })

/** Active reasons of one server-managed list (any staff member may read them). */
export const reasonLists = {
  get: (listCode: string) => api<S['StaffReasonList']>(`/staff/reason-lists/${encodeURIComponent(listCode)}`),
}

export interface PageArgs { page: number; pageSize: number }

export const people = {
  searchUsers: (body: S['UserSearchRequest']) => api<S['AdminUserList']>('/admin/users/search', { method: 'POST', body }),
  user: (id: string) => api<S['AdminUserDetail']>(`/admin/users/${id}?include=cases,payments,flags`),
  revealPhone: (id: string, reason: Reason, key: string) => post<S['RevealedPhone']>(`/admin/users/${id}/reveal-phone`, { reason }, key),
  restrict: (id: string, body: S['RestrictUserRequest'], etag: Etag, key: string) => post<S['UserRestricted']>(`/admin/users/${id}/restrict`, body, key, etag),
  suspend: (id: string, body: S['SuspendRequest'], etag: Etag, key: string) => post<S['Suspended']>(`/admin/users/${id}/suspend`, body, key, etag),
  reactivate: (id: string, reason: Reason, etag: Etag, key: string) => post<S['Reactivated']>(`/admin/users/${id}/reactivate`, { reason }, key, etag),
  searchProviders: (body: S['ProviderSearchRequest']) => api<S['AdminProviderList']>('/admin/providers/search', { method: 'POST', body }),
  provider: (id: string) => api<S['AdminProviderDetail']>(`/admin/providers/${id}`),
  suspendProvider: (id: string, body: S['ProviderSuspendRequest'], etag: Etag, key: string) =>
    post<S['Suspended']>(`/admin/providers/${id}/suspend`, body, key, etag),
  reactivateProvider: (id: string, reason: Reason, etag: Etag, key: string) =>
    post<S['Reactivated']>(`/admin/providers/${id}/reactivate`, { reason }, key, etag),
}

export interface BookingFilters extends PageArgs {
  status?: string; type?: string; paymentMethod?: string; providerType?: string; wardId?: number; municipalityId?: number
  createdFrom?: string; createdTo?: string; hasOpenCase?: boolean; unpaidCancellationFee?: boolean; active?: boolean
  awaitingConfirmationHours?: number; unassignedWithinHours?: number; sort?: string
}

export const bookings = {
  list: (f: BookingFilters) => api<S['AdminBookingList']>(`/admin/bookings${query({ ...f })}`),
  search: (q: string, f: BookingFilters) => api<S['AdminBookingList']>('/admin/bookings/search', {
    method: 'POST', body: { q, filters: { status: f.status ? f.status.split(',') : [] }, page: f.page, pageSize: f.pageSize },
  }),
  detail: (id: string) => api<S['AdminBookingDetail']>(`/admin/bookings/${id}`),
  cancel: (id: string, body: S['AdminCancelRequest'], key: string) => post<S['AdminCancelled']>(`/admin/bookings/${id}/cancel`, body, key),
  completeManual: (id: string, body: S['CompleteManualRequest'], key: string) =>
    post<S['ManuallyCompleted']>(`/admin/bookings/${id}/complete-manual`, body, key),
}

export interface CaseFilters extends PageArgs { tab?: string; status?: string; type?: string; slaAtRisk?: boolean; assignee?: string; raisedBy?: string; from?: string; to?: string; sort?: string }

export const cases = {
  list: (f: CaseFilters) => api<S['AdminCaseList']>(`/admin/cases${query({ ...f })}`),
  search: (q: string, f: CaseFilters) => api<S['AdminCaseList']>('/admin/cases/search', {
    method: 'POST', body: { q, filters: { type: f.type ? [f.type] : [] }, page: f.page, pageSize: f.pageSize },
  }),
  detail: (id: string) => api<S['AdminCaseDetail']>(`/admin/cases/${id}`),
  evidence: (id: string) => api<S['CaseEvidence']>(`/admin/cases/${id}/evidence`),
  chat: (id: string, cursor?: string) => api<S['CaseChat']>(`/admin/cases/${id}/chat${query({ cursor, limit: 50 })}`),
  note: (id: string, body: string, key: string) => post<S['CaseNoteAdded']>(`/admin/cases/${id}/notes`, { body }, key),
  requestInfo: (id: string, body: S['CaseInfoRequest'], key: string) => post<S['CaseInfoRequested']>(`/admin/cases/${id}/request-info`, body, key),
  startReview: (id: string, key: string) => post<S['CaseStatusAnswer']>(`/admin/cases/${id}/start-review`, undefined, key),
  reject: (id: string, reason: Reason, etag: Etag, key: string) => post<S['CaseRejected']>(`/admin/cases/${id}/reject`, { reason }, key, etag),
  close: (id: string, outcomeNote: string, etag: Etag, key: string) => post<S['CaseStatusAnswer']>(`/admin/cases/${id}/close`, { outcomeNote }, key, etag),
  agents: () => api<S['CaseAgentOptions']>('/admin/cases/agents'),
  assign: (id: string, agentId: string, note: string | null, key: string) => post<S['CaseAssigned']>(`/admin/cases/${id}/assign`, { agentId, note }, key),
  assignMany: (caseIds: string[], agentId: string, note: string | null, key: string) =>
    post<S['CaseBulkAssigned']>('/admin/cases/assign', { caseIds, agentId, note }, key),
  preview: (id: string, body: S['CaseResolveRequest']) => api<S['CaseResolutionPreview']>(`/admin/cases/${id}/resolve/preview`, { method: 'POST', body }),
  resolve: (id: string, body: S['CaseResolveRequest'], etag: Etag, key: string) => post<S['CaseResolved']>(`/admin/cases/${id}/resolve`, body, key, etag),
}

export interface FlagFilters extends PageArgs { status?: string; source?: string; severity?: string; targetType?: string; flagType?: string; from?: string; to?: string }

export const fraud = {
  list: (f: FlagFilters) => api<S['AdminFlagList']>(`/admin/fraud-flags${query({ ...f })}`),
  detail: (id: string) => api<S['AdminFlagDetail']>(`/admin/fraud-flags/${id}`),
  create: (body: S['AdminFlagCreateRequest'], key: string) => post<S['AdminFlagCreated']>('/admin/fraud-flags', body, key),
  note: (id: string, body: string, key: string) => post<S['AdminFlagNoteAdded']>(`/admin/fraud-flags/${id}/notes`, { body }, key),
  close: (id: string, outcome: string, reason: Reason, etag: Etag, key: string) =>
    post<S['AdminFlagClosed']>(`/admin/fraud-flags/${id}/close`, { outcome, reason }, key, etag),
}

export interface ReviewFilters extends PageArgs { status?: string; replyStatus?: string; rating?: number; from?: string; to?: string }

export const reviews = {
  list: (f: ReviewFilters) => api<S['AdminReviewList']>(`/admin/reviews${query({ ...f })}`),
  search: (q: string, f: ReviewFilters) => api<S['AdminReviewList']>('/admin/reviews/search', {
    method: 'POST', body: { q, filters: { status: f.status ? [f.status] : [] }, page: f.page, pageSize: f.pageSize },
  }),
  detail: (id: string) => api<S['AdminReviewDetail']>(`/admin/reviews/${id}`),
  setHidden: (id: string, hide: boolean, reason: Reason, etag: Etag, key: string) =>
    post<S['AdminReviewHidden']>(`/admin/reviews/${id}/${hide ? 'hide' : 'unhide'}`, { reason }, key, etag),
  setReplyHidden: (id: string, hide: boolean, reason: Reason, etag: Etag, key: string) =>
    post<S['AdminReplyHidden']>(`/admin/reviews/${id}/reply/${hide ? 'hide' : 'unhide'}`, { reason }, key, etag),
}

export interface SupportFilters extends PageArgs { tab?: string; type?: string; sla?: string; sort?: string }

export const support = {
  list: (f: SupportFilters) => api<S['SupportCaseList']>(`/support/cases${query({ ...f })}`),
  detail: (id: string) => api<S['SupportCaseDetail']>(`/support/cases/${id}`),
  chat: (id: string, cursor?: string) => api<S['CaseChat']>(`/support/cases/${id}/chat${query({ cursor, limit: 50 })}`),
  note: (id: string, body: string, key: string) => post<S['CaseNoteAdded']>(`/support/cases/${id}/notes`, { body }, key),
  requestInfo: (id: string, body: S['CaseInfoRequest'], key: string) => post<S['CaseInfoRequested']>(`/support/cases/${id}/request-info`, body, key),
  recommend: (id: string, body: S['CaseRecommendRequest'], key: string) => post<S['CaseRecommended']>(`/support/cases/${id}/recommend`, body, key),
  escalate: (id: string, reason: Reason, key: string) => post<S['CaseEscalated']>(`/support/cases/${id}/escalate`, { reason }, key),
}

// ---------- step 10.8: money, reports, settings, staff, audit ----------

const put = <T,>(path: string, body: unknown, key: string, etag?: Etag) =>
  api<T>(path, { method: 'PUT', body, idempotencyKey: key, ...(etag ? { ifMatch: etag } : {}) })

export interface PaymentFilters extends PageArgs { status?: string; method?: string; purpose?: string }
export interface ReconciliationFilters extends PageArgs { date?: string; status?: string; type?: string }
export interface RefundFilters extends PageArgs { status?: string; faultParty?: string }

export const payments = {
  list: (f: PaymentFilters) => api<S['AdminPaymentList']>(`/admin/payments${query({ ...f })}`),
  search: (q: string, f: PaymentFilters) =>
    api<S['AdminPaymentList']>('/admin/payments/search', {
      method: 'POST', body: { q, filters: { status: f.status ? [f.status] : [] }, page: f.page, pageSize: f.pageSize },
    }),
  detail: (id: string) => api<S['AdminPaymentDetail']>(`/admin/payments/${id}`),
  reconciliation: (f: ReconciliationFilters) => api<S['ReconciliationList']>(`/admin/payments/reconciliation${query({ ...f })}`),
  runReconciliation: (date: string, key: string) =>
    post<S['ReconciliationRunSummary']>('/admin/payments/reconciliation/run', { date }, key),
  resolve: (id: string, body: S['ResolveExceptionInput'], etag: Etag, key: string) =>
    post<S['ExceptionResolved']>(`/admin/payments/reconciliation/${id}/resolve`, body, key, etag),
}

export const refunds = {
  list: (f: RefundFilters) => api<S['RefundList']>(`/admin/refunds${query({ ...f })}`),
  detail: (id: string) => apiWithEtag<S['RefundDetail']>(`/admin/refunds/${id}`),
  approve: (id: string, reason: Reason, etag: Etag, key: string) =>
    post<S['RefundResult']>(`/admin/refunds/${id}/approve`, { reason }, key, etag),
  decline: (id: string, reason: Reason, etag: Etag, key: string) =>
    post<S['RefundResult']>(`/admin/refunds/${id}/decline`, { reason }, key, etag),
  recordManual: (id: string, body: Omit<S['ManualRefundInput'], 'reason'>, reason: Reason, etag: Etag, key: string) =>
    post<S['RefundResult']>(`/admin/refunds/${id}/record-manual`, { ...body, reason }, key, etag),
}

export const payouts = {
  runs: (f: PageArgs & { status?: string }) => api<S['PayoutRunList']>(`/admin/payouts/runs${query({ ...f })}`),
  run: (id: string) => apiWithEtag<S['PayoutRunDetail']>(`/admin/payouts/runs/${id}`),
  prepare: (periodStart: string, periodEnd: string, key: string) =>
    post<S['PayoutRunCreated']>('/admin/payouts/runs', { periodStart, periodEnd }, key),
  approve: (id: string, confirmTotal: number, reason: Reason, etag: Etag, key: string) =>
    post<S['RunStatusResult']>(`/admin/payouts/runs/${id}/approve`, { confirmTotal, reason }, key, etag),
  recordTransfer: (id: string, lineId: string, transferReference: string, transferDate: string, etag: Etag, key: string) =>
    post<S['LineResult']>(`/admin/payouts/runs/${id}/lines/${lineId}/record-transfer`, { transferReference, transferDate }, key, etag),
  markFailed: (id: string, lineId: string, reason: Reason, etag: Etag, key: string) =>
    post<S['LineResult']>(`/admin/payouts/runs/${id}/lines/${lineId}/mark-failed`, { reason }, key, etag),
  close: (id: string, etag: Etag, key: string) => post<S['RunStatusResult']>(`/admin/payouts/runs/${id}/mark-paid`, {}, key, etag),
  cancel: (id: string, reason: Reason, etag: Etag, key: string) =>
    post<S['RunStatusResult']>(`/admin/payouts/runs/${id}/cancel`, { reason }, key, etag),
  balances: (f: PageArgs & { payable?: boolean }) => api<S['ProviderBalanceList']>(`/admin/payouts/balances${query({ ...f })}`),
  statement: (providerId: string, f: PageArgs & { from?: string; to?: string }) =>
    api<S['EarningsPage']>(`/admin/payouts/balances/${providerId}${query({ ...f })}`),
  settlements: () => api<S['SettlementOverview']>('/admin/payouts/settlements'),
  recordSettlement: (body: S['SettlementInput'], key: string) => post<S['SettlementRecorded']>('/admin/payouts/settlements', body, key),
  accounts: (f: PageArgs & { status?: string }) => api<S['PayoutAccountReviewList']>(`/admin/payout-accounts${query({ ...f })}`),
  acceptAccount: (id: string, reason: Reason, etag: Etag, key: string) =>
    post<S['AccountDecision']>(`/admin/payout-accounts/${id}/accept`, { reason }, key, etag),
  rejectAccount: (id: string, reason: Reason, etag: Etag, key: string) =>
    post<S['AccountDecision']>(`/admin/payout-accounts/${id}/reject`, { reason }, key, etag),
}

export interface ReportFilters { from: string; to: string; categoryId?: string; municipalityId?: string; providerType?: string }

/** A report: totals, one row per day or provider, and notes (server `ReportResult`). */
export interface ReportResult {
  report: string; from: string; to: string
  summary: Record<string, unknown>; columns: string[]; rows: Record<string, unknown>[]; notes: string[]
}

export const reports = {
  run: (report: string, f: ReportFilters) => api<ReportResult>(`/admin/reports/${report}${query({ ...f })}`),
  csv: (report: string, f: ReportFilters) =>
    apiFile(`/admin/reports/${report}${query({ ...f, format: 'csv' })}`, `${report}_${f.from}_${f.to}.csv`),
  categories: () => api<S['CategoryList']>('/catalog/categories', { auth: false }),
  municipalities: (districtId: number) => api<S['GeoAreaList']>(`/geo/areas${query({ level: 'Municipality', parentId: districtId })}`, { auth: false }),
  /** Every district: districts are listed per province (Nepal has 7), so this asks for each province's districts. */
  districts: async (): Promise<S['GeoAreaList']['items']> => {
    const provinces = await api<S['GeoAreaList']>(`/geo/areas${query({ level: 'Province' })}`, { auth: false })
    const lists = await Promise.all((provinces.items ?? []).map((p) =>
      api<S['GeoAreaList']>(`/geo/areas${query({ level: 'District', parentId: p.id })}`, { auth: false })))
    return lists.flatMap((l) => l.items ?? []).sort((x, y) => (x.nameEn ?? x.name ?? '').localeCompare(y.nameEn ?? y.name ?? ''))
  },
}

export interface AuditFilters extends PageArgs { actorId?: string; action?: string; targetType?: string; targetId?: string; from: string; to: string }

export const audit = {
  list: (f: AuditFilters) => api<S['AuditLogPage']>(`/admin/audit-logs${query({ ...f })}`),
  search: (body: S['AuditLogSearch']) => api<S['AuditLogPage']>('/admin/audit-logs/search', { method: 'POST', body }),
  detail: (id: string) => api<S['AuditLogDetail']>(`/admin/audit-logs/${encodeURIComponent(id)}`),
}

export const settings = {
  get: () => api<S['SettingsView']>('/admin/settings'),
  save: (group: string, changes: S['SettingChange'][], reason: Reason, etag: Etag, key: string) =>
    put<S['SettingsSaved']>('/admin/settings', { group, changes, reason }, key, etag),
  areas: (parentType?: string, parentId?: number) => api<S['AdminAreaList']>(`/admin/areas${query({ parentType, parentId })}`),
  disableAreas: (body: Omit<S['AdminAreaChangeRequest'], 'reason'>, reason: Reason, key: string) =>
    post<S['AreasDisabled']>('/admin/areas/disable', { ...body, reason }, key),
  enableAreas: (body: Omit<S['AdminAreaChangeRequest'], 'reason'>, reason: Reason, key: string) =>
    post<S['AreasEnabled']>('/admin/areas/enable', { ...body, reason }, key),
  reasons: (listCode: string) => api<S['AdminReasonList']>(`/admin/reason-codes${query({ listCode, includeInactive: true })}`),
  addReason: (body: S['AdminReasonCreateRequest'], key: string) => post<S['AdminReasonItem']>('/admin/reason-codes', body, key),
  updateReason: (listCode: string, code: string, body: S['AdminReasonUpdateRequest'], etag: Etag, key: string) =>
    put<S['AdminReasonItem']>(`/admin/reason-codes/${encodeURIComponent(listCode)}/${encodeURIComponent(code)}`, body, key, etag),
}

export const staff = {
  list: (f: PageArgs & { role?: string; status?: string }) => api<S['StaffList']>(`/admin/staff${query({ ...f })}`),
  detail: (id: string) => api<S['StaffDetail']>(`/admin/staff/${id}`),
  permissions: () => api<S['PermissionCatalogue']>('/admin/permissions'),
  create: (body: S['StaffCreateInput'], key: string) => post<S['StaffCreated']>('/admin/staff', body, key),
  update: (id: string, body: S['StaffUpdateInput'], etag: Etag, key: string) => put<S['StaffUpdated']>(`/admin/staff/${id}`, body, key, etag),
  deactivate: (id: string, reason: Reason, etag: Etag, key: string) => post<S['StaffDeactivated']>(`/admin/staff/${id}/deactivate`, { reason }, key, etag),
  reactivate: (id: string, reason: Reason, etag: Etag, key: string) => post<S['StaffReactivated']>(`/admin/staff/${id}/reactivate`, { reason }, key, etag),
  resetPassword: (id: string, reason: Reason, key: string) => post<S['StaffPasswordReset']>(`/admin/staff/${id}/reset-password`, { reason }, key),
}
