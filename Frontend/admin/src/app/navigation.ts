/** Sidebar entries (admin specs §0 Shell). Each is shown only with its permission; the API checks again. */
export interface NavItem { label: string; to: string; permission: string; icon: string }
export interface NavGroup { label: string; items: NavItem[] }

export const navigation: NavGroup[] = [
  { label: 'Overview', items: [{ label: 'Dashboard', to: '/', permission: 'dashboard.view', icon: '◧' }] },
  { label: 'Verification', items: [{ label: 'Verification queue', to: '/kyc', permission: 'kyc.review', icon: '✓' }] },
  {
    label: 'Catalog',
    items: [
      { label: 'Categories', to: '/catalog/categories', permission: 'catalog.manage', icon: '▦' },
      { label: 'Services', to: '/catalog/services', permission: 'catalog.manage', icon: '☰' },
      { label: 'Pricing & commission', to: '/catalog/pricing', permission: 'pricing.manage', icon: '₨' },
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
