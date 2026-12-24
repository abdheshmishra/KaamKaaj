import type { Tone } from './Chip'

/** Tone for each status word the 10.7 screens show (the text always says the status too). */
export const statusTones: Record<string, Tone> = {
  // accounts
  Active: 'success', PendingProfile: 'neutral', Restricted: 'warning', Suspended: 'danger', Deactivated: 'neutral', Anonymised: 'neutral',
  // providers
  Approved: 'success', Submitted: 'info', UnderReview: 'brand', ChangesRequested: 'warning', Rejected: 'danger', Draft: 'neutral',
  // bookings
  Requested: 'info', Assigned: 'info', Accepted: 'brand', WorkerEnRoute: 'brand', Arrived: 'brand', Inspection: 'brand',
  QuotationPending: 'warning', QuotationApproved: 'brand', InProgress: 'brand', WorkSubmitted: 'warning', Completed: 'success',
  Disputed: 'danger', Cancelled: 'neutral', Refunded: 'neutral',
  // cases
  Open: 'info', AwaitingInformation: 'warning', Resolved: 'success',
  // flags and reviews
  Dismissed: 'neutral', Actioned: 'success', Visible: 'success', Hidden: 'warning',
  // payments and SLA
  Pending: 'warning', Paid: 'success', Failed: 'danger', CashMismatch: 'danger', PartiallyRefunded: 'neutral',
  OnTime: 'success', AtRisk: 'warning', Overdue: 'danger',
  High: 'danger', Medium: 'warning', Low: 'neutral',
  // refunds, payouts, reconciliation, payout accounts (10.8)
  Declined: 'neutral', Processed: 'success', PartlyFailed: 'danger', Held: 'warning', Ignored: 'neutral',
  PendingReview: 'warning', PendingRecovery: 'warning', Replaced: 'neutral',
}
