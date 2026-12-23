import { api, apiWithEtag } from './client'
import type { BookingStatus, PaymentMethod } from './bookings'

/** Payments (step 9.8): what is owed on a booking, paying online or in cash, receipts; provider money and payouts. */
export type PaymentPurpose = 'BookingPayment' | 'CancellationFee' | 'InspectionFee'
export type PaymentStatus = 'Pending' | 'Paid' | 'Failed' | 'CashMismatch' | 'Refunded' | 'PartiallyRefunded'
export type PaymentAction = 'payOnline' | 'switchToCash' | 'switchToOnline' | 'confirmCash' | 'viewReceipt'

export interface PaymentItem {
  paymentPublicId: string
  purpose: PaymentPurpose
  method: PaymentMethod
  onlineProvider: string | null
  status: PaymentStatus
  amountDue: number
  lines: { label: string; amount: number }[]
  cashRecordedAmount: number | null
  customerConfirmedAmount: number | null
  attemptCount: number
  lastAttempt: { status: string; atUtc: string; reference: string | null } | null
  paidAtUtc: string | null
  receiptAvailable: boolean
  allowedActions: PaymentAction[]
}

export interface BookingPayment {
  bookingPublicId: string
  bookingNumber: string
  bookingStatus: BookingStatus
  paymentMethod: PaymentMethod
  paymentActionsPaused: boolean
  items: PaymentItem[]
}

export interface OnlineCheckout {
  paymentPublicId: string
  attemptId: string
  amount: number
  onlineProvider: string
  launch: { httpMethod: 'GET' | 'POST'; url: string; formFields: Record<string, string> }
  expiresAtUtc: string
}

export interface PaymentVerification {
  paymentPublicId: string
  status: PaymentStatus
  verification: 'Verified' | 'Failed' | 'StillPending'
  paidAtUtc: string | null
  receiptAvailable: boolean
}

export interface Receipt {
  receiptNumber: string
  paymentPublicId: string
  purpose: PaymentPurpose
  documentType: string
  bookingNumber: string
  issuedAtUtc: string
  customerName: string | null
  provider: { displayName: string; type: string; companyRegistrationNo: string | null; panVatNo: string | null }
  service: string
  area: string | null
  lines: { label: string; amount: number }[]
  total: number
  payment: { method: PaymentMethod; onlineProvider: string | null; status: PaymentStatus; paidAtUtc: string | null; transactionReference: string | null }
  refunds: { amount: number; method: string; status: string; manualTransferRef: string | null; processedAtUtc: string | null }[]
  taxNote: string | null
}

export interface CashRecorded {
  paymentPublicId: string
  purpose: PaymentPurpose
  status: PaymentStatus
  amountDue: number
  cashRecordedAmount: number
  differsFromDue: boolean
  awaitingCustomerConfirmation: boolean
}

export interface CashConfirmed {
  paymentPublicId: string
  status: PaymentStatus
  cashRecordedAmount: number | null
  customerConfirmedAmount: number | null
  message: string | null
}

export const paymentsApi = {
  get: (bookingId: string) => api<BookingPayment>(`/bookings/${bookingId}/payment`),
  changeMethod: (bookingId: string, method: PaymentMethod) =>
    api<BookingPayment>(`/bookings/${bookingId}/payment-method`, { method: 'PUT', body: { method } }),
  initiate: (bookingId: string, purpose: PaymentPurpose, returnUrl: string, idempotencyKey: string) =>
    api<OnlineCheckout>('/payments/initiate', { method: 'POST', body: { bookingId, purpose, returnUrl }, idempotencyKey }),
  verify: (paymentId: string, attemptId: string, providerReturn: Record<string, string>, idempotencyKey: string) =>
    api<PaymentVerification>(`/payments/${paymentId}/verify`,
      { method: 'POST', body: { attemptId, providerReturn }, idempotencyKey }),
  confirmCash: (bookingId: string, purpose: PaymentPurpose, amount: number, idempotencyKey: string) =>
    api<CashConfirmed>(`/bookings/${bookingId}/cash/confirm`, { method: 'POST', body: { purpose, amount }, idempotencyKey }),
  recordCash: (bookingId: string, purpose: PaymentPurpose, amount: number, idempotencyKey: string) =>
    api<CashRecorded>(`/bookings/${bookingId}/cash/record`, { method: 'POST', body: { purpose, amount }, idempotencyKey }),
  receipt: (bookingId: string, paymentId?: string) =>
    api<Receipt>(`/bookings/${bookingId}/receipt${paymentId ? `?paymentId=${paymentId}` : ''}`),
}

// ---------- provider and company money ----------

export interface EarningRow {
  bookingPublicId: string
  bookingNumber: string
  completedAtUtc: string
  service: string
  method: PaymentMethod
  gross: number
  commissionPercent: number
  commission: number
  net: number
  paymentStatus: string
  payoutStatus: 'Pending' | 'IncludedInPayout' | 'OnHoldDispute' | 'OnHoldAccountReview' | 'CommissionOwed' | 'Settled' | string
  payoutDate: string | null
  member?: { publicId: string; firstName: string | null } | null
}

export interface EarningsSummary {
  from: string
  to: string
  gross: number
  commission: number
  net: number
  cashCommissionOwed: number
  cashCommissionJobs: { bookingNumber: string; commission: number }[]
  settlements: { recordedAtUtc: string; amount: number; method: string; reference: string | null }[]
  nextPayout: { expectedDate: string; periodStart: string; periodEnd: string; estimatedAmount: number; heldAmount: number; payoutAccountStatus: string }
}

export interface EarningsPage {
  items: EarningRow[]
  deductions: { type: string; bookingNumber: string | null; amount: number; payoutDate: string | null }[]
  page: number
  pageSize: number
  totalCount: number
  summary?: EarningsSummary | null
}

export interface PayoutItem {
  payoutPublicId: string
  periodStart: string
  periodEnd: string
  grossPayable: number
  cashCommissionDeducted: number
  refundRecoveryDeducted: number
  amount: number
  status: 'Pending' | 'Held' | 'Paid' | 'Failed' | string
  holdReason: string | null
  transferReference: string | null
  paidAtUtc: string | null
  accountLast4: string | null
}

export interface PayoutDetail {
  payoutPublicId: string
  status: string
  amount: number
  lines: { bookingNumber: string; net: number }[]
  deductions: { type: string; bookingNumber: string | null; amount: number }[]
}

export interface CompanyReport {
  from: string
  to: string
  jobsCompletedByMember: { member: string | null; completed: number }[]
  cancellationsByCompany: number
  averageRating: number | null
  ratingCount: number
  medianAcceptMinutes: number | null
  medianAssignLeadHours: number | null
}

export interface MaskedPayoutAccount {
  payoutAccountPublicId: string
  method: string
  accountHolderName: string
  bankOrWalletName: string
  branchName: string | null
  accountNumberMasked: string
  status: string
  holderNameMismatch: boolean
  rejectionReason?: string | null
}

export interface PayoutAccountView { active: MaskedPayoutAccount | null; pending: MaskedPayoutAccount | null; lastRejected: MaskedPayoutAccount | null }

export interface PayoutAccountInput { method: 'BankTransfer'; accountHolderName: string; bankOrWalletName: string; branchName: string; accountNumber: string }

const range = (from?: string, to?: string) => `from=${from ?? ''}&to=${to ?? ''}`

export const moneyApi = {
  earnings: (from: string, to: string, page = 1) =>
    api<EarningsPage>(`/provider/earnings?${range(from, to)}&page=${page}&pageSize=50`),
  summary: (from: string, to: string) => api<EarningsSummary>(`/provider/earnings/summary?${range(from, to)}`),
  companyEarnings: (from: string, to: string, page = 1) =>
    api<EarningsPage>(`/company/earnings?${range(from, to)}&page=${page}&pageSize=50`),
  companyReport: (from: string, to: string) => api<CompanyReport>(`/company/reports?${range(from, to)}`),
  payouts: () => api<{ items: PayoutItem[]; totalCount: number }>('/provider/payouts?pageSize=50'),
  payout: (id: string) => api<PayoutDetail>(`/provider/payouts/${id}`),
  /** Null when no account was ever added (the API answers 404 PAYOUT_ACCOUNT_MISSING). */
  payoutAccount: () => apiWithEtag<PayoutAccountView>('/provider/payout-account'),
  savePayoutAccount: (input: PayoutAccountInput, etag: string | null, idempotencyKey: string) =>
    api<{ pending: MaskedPayoutAccount; message: string; warning: string | null }>('/provider/payout-account', {
      method: 'PUT', body: input, idempotencyKey,
      ...(etag ? { ifMatch: etag } : { headers: { 'If-None-Match': '*' } }),
    }),
}
