export const roleLabels: Record<string, string> = {
  Customer: 'Customer', IndividualWorker: 'Worker', CompanyAdmin: 'Company admin', CompanyMember: 'Company member',
}

export const userStatuses = ['Active', 'Restricted', 'Suspended', 'PendingProfile', 'Deactivated'] as const

export const providerTypeLabels: Record<string, string> = { Individual: 'Individual worker', Company: 'Company' }

export const providerStatuses = ['Approved', 'Suspended', 'UnderReview', 'Submitted', 'ChangesRequested', 'Rejected', 'Draft'] as const

/** What a restriction stops the person doing (from the API's `blocks`). */
export const blockLabels: Record<string, string> = {
  createBooking: 'Making new bookings', acceptJobs: 'Accepting new jobs', sendQuotes: 'Sending quotes', useApp: 'Using the app',
}
