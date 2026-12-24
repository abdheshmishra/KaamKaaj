export const targetPaths: Record<string, string> = { User: '/people/users/', Provider: '/people/providers/', Booking: '/bookings/' }

export const targetLabels: Record<string, string> = { User: 'Person', Provider: 'Provider', Booking: 'Booking' }

/** Flags raised by the automatic rules (FraudRules) say what they found in plain words. */
export const flagTypeLabels: Record<string, string> = {
  'many-cancellations': 'Many cancellations', 'cash-mismatch': 'Cash amounts don’t match', 'otp-failures': 'Many failed sign-in codes',
}
