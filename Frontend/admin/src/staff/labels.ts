/** Words for the staff screens (AD-16). */

export const roleLabels: Record<string, string> = { Admin: 'Admin', SupportAgent: 'Support agent' }

/** A Nepal mobile number as the server accepts it: 98xxxxxxxx / 97xxxxxxxx, optionally with +977. */
export function isNepalMobile(text: string): boolean {
  return /^(\+?977[- ]?)?9[78]\d{8}$/.test(text.replace(/\s+/g, ''))
}
