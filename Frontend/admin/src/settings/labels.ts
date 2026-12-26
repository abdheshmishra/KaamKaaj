/** Words for the settings screens (AD-15). */

export const groupLabels: Record<string, string> = {
  booking: 'Bookings', quotes: 'Quotes', 'sign-in': 'Sign-in codes', staff: 'Staff accounts', providers: 'Providers', trust: 'Fraud rules', retention: 'Data keeping',
}

export const readOnlyLabels: Record<string, string> = {
  'review.window-days': 'Review window (days after completion)',
  'dispute.window-days': 'Problem report window (days after completion)',
  'chat.after-completion-days': 'Chat stays open (days after completion)',
  'noshow.grace-minutes': 'No-show grace (minutes)',
  'payout.weekday': 'Payout day',
  'support.hours': 'Support hours',
  'retention.other': 'Kept for now (until the owner decides OD-09)',
  'whatsapp.messages': 'WhatsApp messages',
  'sms.gateway': 'SMS company',
  'payments.online-provider': 'Online payment company',
}

/** The server's reason lists (Core `ReasonLists.All`), with who sees each. */
export const reasonListLabels: Record<string, string> = {
  'customer-cancel': 'Customer cancels a booking',
  'provider-reject': 'Provider turns down a request',
  'provider-cancel': 'Provider cancels a booking',
  'problem-report': 'Customer reports a problem',
  'contact-support': 'Contact support topics',
  'kyc-decision': 'Verification decisions',
  restriction: 'Account restrictions',
  'review-hide': 'Hiding reviews',
  refund: 'Refunds',
  'admin-cancel': 'Admin cancels a booking',
  'quote-reject': 'Customer turns down a quote',
  'message-report': 'Reporting a chat message',
  'company-member-unavailable': 'Company member unavailable',
  'support-escalation': 'Support escalations',
  'system-cancel': 'Automatic cancellations',
}
