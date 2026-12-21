import { useQuery } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { ChevronRight } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { catalogApi } from '../../api/catalog'
import { priceLine } from '../../catalog/price'
import { AppText } from '../../components/AppText'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { color, radius, space, tint } from '../../theme'

/** C-03 Services in a category, with booking type tags and the starting price. */
export default function CategoryScreen() {
  const { t, i18n } = useTranslation()
  const { categoryId } = useLocalSearchParams<{ categoryId: string }>()
  const services = useQuery({
    queryKey: ['category-services', categoryId, i18n.language], queryFn: () => catalogApi.categoryServices(categoryId),
  })

  return (
    <Screen back title={services.data?.category.name} onRefresh={() => void services.refetch()} refreshing={services.isRefetching}>
      {services.isPending ? <LoadingState />
        : services.isError ? <ErrorState error={services.error} onRetry={() => void services.refetch()} />
        : (
          <>
            {services.data.category.description && <AppText tone="muted">{services.data.category.description}</AppText>}
            {services.data.items.length === 0 ? <EmptyState message={t('category.empty')} /> : services.data.items.map((s, i) => (
              <Pressable key={s.serviceId} accessibilityRole="button" testID={`service-${i}`} onPress={() => router.push(`/service/${s.serviceId}`)}>
                {({ pressed }) => (
                  <Card style={[styles.card, pressed && { opacity: 0.8 }]}>
                    <View style={{ flex: 1, gap: space[1] }}>
                      <AppText variant="bodyStrong">{s.name}</AppText>
                      {s.description && <AppText variant="small" tone="muted" numberOfLines={2}>{s.description}</AppText>}
                      <AppText variant="bodyStrong" tone="primary">{priceLine(t, s, i18n.language)}</AppText>
                      <View style={styles.tags}>
                        {s.bookingMode !== 'Quotation' && <Tag text={t('category.fixedPrice')} index={0} />}
                        {s.bookingMode !== 'FixedPrice' && <Tag text={t('category.getQuotes')} index={2} />}
                      </View>
                    </View>
                    <ChevronRight color={color.textMuted} size={20} />
                  </Card>
                )}
              </Pressable>
            ))}
          </>
        )}
    </Screen>
  )
}

function Tag({ text, index }: { text: string; index: number }) {
  return (
    <View style={[styles.tag, { backgroundColor: tint[index].bg }]}>
      <AppText variant="caption" style={{ color: tint[index].fg }}>{text}</AppText>
    </View>
  )
}

const styles = StyleSheet.create({
  card: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  tags: { flexDirection: 'row', gap: space[1], marginTop: space[1] },
  tag: { borderRadius: radius.full, paddingHorizontal: space[2], paddingVertical: 2 },
})
