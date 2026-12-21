import { LinearGradient } from 'expo-linear-gradient'
import type { ReactNode } from 'react'
import { StyleSheet } from 'react-native'
import { gradientBrand, radius, space } from '../theme'

/** The indigo-to-violet welcome band (D-077): home and welcome screens only. */
export function BrandBand({ children }: { children: ReactNode }) {
  return (
    <LinearGradient colors={gradientBrand} start={{ x: 0, y: 0 }} end={{ x: 1, y: 1 }} style={styles.band}>
      {children}
    </LinearGradient>
  )
}

const styles = StyleSheet.create({
  band: { borderRadius: radius.lg, padding: space[6], gap: space[3] },
})
