export const bookingStatusLabels: Record<string, string> = {
  Requested: 'Waiting for provider', Assigned: 'Assigned', Accepted: 'Confirmed', WorkerEnRoute: 'On the way', Arrived: 'Arrived',
  Inspection: 'Inspecting', QuotationPending: 'Quote sent', QuotationApproved: 'Quote approved', InProgress: 'In progress',
  WorkSubmitted: 'Waiting for customer confirmation', Completed: 'Completed', Disputed: 'Problem reported', Cancelled: 'Cancelled',
  Refunded: 'Refunded',
}

export const bookingTypeLabels: Record<string, string> = { FixedPrice: 'Fixed price', Quotation: 'Quotation', Inspection: 'Inspection' }

/** Statuses after the worker set off: an admin cancel must then say whether the customer caused it. */
export const travelledStatuses = new Set(['WorkerEnRoute', 'Arrived', 'Inspection', 'QuotationPending', 'QuotationApproved'])
