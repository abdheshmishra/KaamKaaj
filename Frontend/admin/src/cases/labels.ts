export const caseTypeLabels: Record<string, string> = {
  Complaint: 'Complaint', Dispute: 'Dispute', ContactSupport: 'Contact support', CompletionFollowUp: 'Completion follow-up', NoShow: 'No-show',
}

export const caseStatusLabels: Record<string, string> = {
  Open: 'Open', UnderReview: 'Under review', AwaitingInformation: 'Waiting for information', Resolved: 'Resolved', Rejected: 'Rejected',
}

export const outcomeLabels: Record<string, string> = {
  NoAction: 'No action', PriceReduction: 'Reduce the price', PartialRefund: 'Partial refund', FullRefund: 'Full refund',
  Rework: 'Rework visit', ProviderPenalty: 'Warning to the provider', CustomerPenalty: 'Warning to the customer',
}

export const moneyOutcomes = new Set(['PriceReduction', 'PartialRefund', 'FullRefund'])

export const outcomeOrder = ['NoAction', 'PriceReduction', 'PartialRefund', 'FullRefund', 'Rework', 'ProviderPenalty', 'CustomerPenalty']

export const roleLabels: Record<string, string> = {
  Customer: 'Customer', Provider: 'Provider', Support: 'Support', Admin: 'Admin', System: 'System',
}
