/** Words for the money screens (AD-11 refunds, AD-17, AD-19). Codes come from the server's enums. */

export const purposeLabels: Record<string, string> = {
  BookingPayment: 'Service payment', CancellationFee: 'Cancellation fee', InspectionFee: 'Inspection fee',
}

export const paymentStatusLabels: Record<string, string> = {
  Pending: 'Pending', Paid: 'Paid', Failed: 'Failed', CashMismatch: 'Cash mismatch', Refunded: 'Refunded', PartiallyRefunded: 'Partly refunded',
}

export const exceptionTypeLabels: Record<string, string> = {
  MissingOnPlatform: 'Missing on platform', MissingAtProvider: 'Missing at payment company', AmountMismatch: 'Amount differs',
  StatusMismatch: 'Status differs', CashMismatch: 'Cash mismatch',
}

export const refundStatusLabels: Record<string, string> = {
  Requested: 'Waiting for approval', Approved: 'Sent to payment company', Declined: 'Declined', Processed: 'Refunded', Failed: 'Failed',
}

export const refundMethodLabels: Record<string, string> = { ProviderReversal: 'Online (payment company)', ManualTransfer: 'Manual transfer' }

export const runStatusLabels: Record<string, string> = {
  Draft: 'Draft', Approved: 'Approved', Paid: 'Paid', PartlyFailed: 'Partly failed', Cancelled: 'Cancelled',
}

export const lineStatusLabels: Record<string, string> = { Pending: 'To transfer', Paid: 'Paid', Failed: 'Failed', Held: 'Held' }

export const settlementMethodLabels: Record<string, string> = {
  BankTransfer: 'Bank transfer', Wallet: 'Wallet', CashAtOffice: 'Cash at office', DeductedFromPayout: 'Taken from a payout',
}

export const accountStatusLabels: Record<string, string> = {
  PendingReview: 'Waiting for review', Active: 'Active', Replaced: 'Replaced', Rejected: 'Rejected',
}

/** Ledger account names as an accountant would read them. */
export const ledgerAccountLabels: Record<string, string> = {
  PaymentClearing: 'Payment clearing', CustomerReceivable: 'Due from customer', ProviderPayable: 'Owed to provider',
  ProviderCashCommissionDue: 'Cash commission due', PlatformCommission: 'Platform commission', RefundsPayable: 'Refunds to pay',
  CashHeldByProvider: 'Cash held by provider', PlatformBank: 'Platform bank', PlatformRefundExpense: 'Refund cost (platform)',
}

/** The Friday-to-Thursday payout weeks that have ended, newest first (the server refuses any other period). */
export function endedPayoutWeeks(todayIso: string, count = 8): { start: string; end: string }[] {
  const at = new Date(`${todayIso}T00:00:00Z`)
  // Step back to the last Thursday strictly before today.
  do at.setUTCDate(at.getUTCDate() - 1)
  while (at.getUTCDay() !== 4)
  const weeks: { start: string; end: string }[] = []
  for (let i = 0; i < count; i++) {
    const end = at.toISOString().slice(0, 10)
    const start = new Date(at); start.setUTCDate(start.getUTCDate() - 6)
    weeks.push({ start: start.toISOString().slice(0, 10), end })
    at.setUTCDate(at.getUTCDate() - 7)
  }
  return weeks
}

/** True when the value is a positive amount with at most 2 decimals (server money rule). */
export function isMoney(text: string): boolean {
  return /^\d{1,9}(\.\d{1,2})?$/.test(text.trim()) && Number(text) > 0
}
