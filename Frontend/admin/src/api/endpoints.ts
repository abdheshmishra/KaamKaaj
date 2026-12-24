import { api, apiWithEtag, query } from './client'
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
