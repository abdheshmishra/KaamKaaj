import { Platform } from 'react-native'

/**
 * Design tokens (Documentation/03_UX_Design/DESIGN_SYSTEM.md §2, colours D-077). Same names and values as the web's
 * `Frontend/web/src/styles/tokens.css` (color.primary ↔ --color-primary); theme.test.ts fails if the two drift.
 * Brand colours change here and in tokens.css only (OD-01). Light theme only (dark: not MVP).
 */
export const color = {
  primary: '#3448c5',
  primaryHover: '#2a3aa3',
  primarySubtle: '#eef1ff',
  onPrimary: '#ffffff',
  accent: '#f59e0b',
  accentSubtle: '#fff6e0',
  violet: '#6d4bd8',
  bg: '#f5f6fb',
  surface: '#ffffff',
  border: '#e3e6f0',
  borderStrong: '#8a93ab',
  text: '#141a2e',
  textMuted: '#566079',
  success: '#157a47',
  successSubtle: '#e6f5ec',
  warning: '#8f5200',
  warningSubtle: '#fff4de',
  danger: '#b42330',
  dangerSubtle: '#fdecee',
  info: '#3448c5',
  infoSubtle: '#eef1ff',
  focus: '#3448c5',
} as const

/** Soft tints for service tiles (background / letter), one per tile in turn. */
export const tint = [
  { bg: '#eef1ff', fg: '#3448c5' },
  { bg: '#e3f6f3', fg: '#0f6b5e' },
  { bg: '#fff4de', fg: '#8f5200' },
  { bg: '#fdebf3', fg: '#a3245f' },
  { bg: '#e6f3fd', fg: '#155f93' },
  { bg: '#f1ecff', fg: '#5b3cc4' },
] as const

/** The brand gradient: home welcome band and brand mark only. */
export const gradientBrand = ['#3448c5', '#5a46d2', '#6d4bd8'] as const

/** 4 px spacing scale (space.1 = 4 … space.12 = 48). */
export const space = { 1: 4, 2: 8, 3: 12, 4: 16, 5: 20, 6: 24, 8: 32, 10: 40, 12: 48 } as const

export const radius = { sm: 6, md: 12, lg: 18, full: 9999 } as const

/** Font files loaded in the root layout; Devanagari is used for Nepali text. */
export const fontFamily = {
  regular: 'NotoSans_400Regular',
  medium: 'NotoSans_500Medium',
  semibold: 'NotoSans_600SemiBold',
  bold: 'NotoSans_700Bold',
  neRegular: 'NotoSansDevanagari_400Regular',
  neSemibold: 'NotoSansDevanagari_600SemiBold',
  neBold: 'NotoSansDevanagari_700Bold',
} as const

/** Type scale (size / line height). Nepali gets +2 px line height (design system §2.2). */
export const font = {
  display: { fontSize: 28, lineHeight: 36, weight: 'bold' },
  h1: { fontSize: 24, lineHeight: 32, weight: 'bold' },
  h2: { fontSize: 18, lineHeight: 26, weight: 'semibold' },
  body: { fontSize: 16, lineHeight: 24, weight: 'regular' },
  bodyStrong: { fontSize: 16, lineHeight: 24, weight: 'semibold' },
  small: { fontSize: 14, lineHeight: 20, weight: 'regular' },
  caption: { fontSize: 12, lineHeight: 16, weight: 'medium' },
} as const

export type FontVariant = keyof typeof font

/** Card shadow (elevation.1), indigo-tinted like the web. */
export const elevation1 = Platform.select({
  android: { elevation: 2 },
  default: { shadowColor: '#3448c5', shadowOpacity: 0.08, shadowRadius: 8, shadowOffset: { width: 0, height: 2 } },
})

/** Page side padding on phones. */
export const pagePadding = 16

/** The smallest touch target (design system: 44 × 44). */
export const touchTarget = 44
