import { color, fontFamily } from '../theme'

/** Shared look of the bottom tab bar (design system: bottom navigation on phones), with the language's font. */
export function tabScreenOptions(language: string) {
  return {
    headerShown: false,
    tabBarActiveTintColor: color.primary,
    tabBarInactiveTintColor: color.textMuted,
    tabBarStyle: { backgroundColor: color.surface, borderTopColor: color.border, minHeight: 64 },
    tabBarLabelStyle: { fontFamily: language === 'ne' ? fontFamily.neSemibold : fontFamily.semibold, fontSize: 12 },
  } as const
}
