import type { ReactNode } from 'react'
import { View } from 'react-native'
import { AppText } from './AppText'
import { Card } from './Card'

/** A card with a heading: one part of a detail screen. */
export function Section({ title, children, testID }: { title?: string; children: ReactNode; testID?: string }) {
  return (
    <Card testID={testID}>
      {title && <AppText variant="h2" accessibilityRole="header">{title}</AppText>}
      {children}
    </Card>
  )
}

/** A label over its value ("Service" / "Tap repair"). */
export function Fact({ label, value }: { label: string; value: string }) {
  return (
    <View style={{ gap: 2 }}>
      <AppText variant="small" tone="muted">{label}</AppText>
      <AppText>{value}</AppText>
    </View>
  )
}
