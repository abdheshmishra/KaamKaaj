/** Sidebar entries (admin specs §0 Shell). Each is shown only with its permission; the API checks again. */
export interface NavItem { label: string; to: string; permission: string; icon: string }
export interface NavGroup { label: string; items: NavItem[] }

export const navigation: NavGroup[] = [
  { label: 'Overview', items: [{ label: 'Dashboard', to: '/', permission: 'dashboard.view', icon: '◧' }] },
  { label: 'My work', items: [{ label: 'My cases', to: '/support/cases', permission: 'cases.assigned', icon: '✉' }] },
  { label: 'Verification', items: [{ label: 'Verification queue', to: '/kyc', permission: 'kyc.review', icon: '✓' }] },
  {
    label: 'People & bookings',
    items: [
      { label: 'Users', to: '/people/users', permission: 'users.view', icon: '☺' },
      { label: 'Providers & companies', to: '/people/providers', permission: 'users.view', icon: '⚒' },
      { label: 'Bookings', to: '/bookings', permission: 'bookings.view', icon: '▤' },
    ],
  },
  {
    label: 'Trust & safety',
    items: [
      { label: 'Cases', to: '/cases', permission: 'disputes.view', icon: '⚖' },
      { label: 'Fraud flags', to: '/trust/flags', permission: 'fraud.manage', icon: '⚑' },
      { label: 'Reviews', to: '/trust/reviews', permission: 'reviews.moderate', icon: '★' },
    ],
  },
  {
    label: 'Catalog',
    items: [
      { label: 'Categories', to: '/catalog/categories', permission: 'catalog.manage', icon: '▦' },
      { label: 'Services', to: '/catalog/services', permission: 'catalog.manage', icon: '☰' },
      { label: 'Pricing & commission', to: '/catalog/pricing', permission: 'pricing.manage', icon: '₨' },
    ],
  },
  {
    label: 'Money',
    items: [
      { label: 'Payments & refunds', to: '/money/payments', permission: 'payments.view', icon: '₹' },
      { label: 'Payouts', to: '/money/payouts', permission: 'payments.view', icon: '⇄' },
    ],
  },
  {
    label: 'Admin',
    items: [
      { label: 'Reports', to: '/reports', permission: 'reports.view', icon: '▥' },
      { label: 'Audit log', to: '/audit', permission: 'audit.view', icon: '⌕' },
      { label: 'Settings', to: '/settings', permission: 'settings.manage', icon: '⚙' },
      { label: 'Staff', to: '/staff', permission: 'staff.manage', icon: '♟' },
    ],
  },
]

/** The first screen this person may open (dashboard when allowed), or null when none is built for them yet. */
export function firstScreen(permissions: Set<string>): string | null {
  for (const group of navigation) {
    for (const item of group.items) if (permissions.has(item.permission)) return item.to
  }
  return null
}
