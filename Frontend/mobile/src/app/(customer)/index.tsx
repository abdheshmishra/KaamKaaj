import { useQuery } from '@tanstack/react-query'
import { StyleSheet, View } from 'react-native'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useMe } from '../../auth/useMe'
import { AppText } from '../../components/AppText'
import { BrandBand } from '../../components/BrandBand'
import { Screen } from '../../components/Screen'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { radius, space, tint } from '../../theme'

interface Category { categoryId: string; name: string; description: string | null }

/** C-02 Home: greeting band and the service categories. Choosing a service and booking come in step 7.2. */
export default function CustomerHome() {
  const { t, i18n } = useTranslation()
  const me = useMe()
  const categories = useQuery({
    queryKey: ['categories', i18n.language],
    queryFn: () => api<{ items: Category[] }>('/catalog/categories', { auth: false }),
  })
  const firstName = me.data?.fullName?.split(' ')[0]

  return (
    <Screen onRefresh={() => void categories.refetch()} refreshing={categories.isRefetching}>
      <BrandBand>
        <AppText variant="display" tone="onPrimary">{firstName ? t('home.greeting', { name: firstName }) : t('home.title')}</AppText>
        <AppText tone="onPrimary">{t('home.intro')}</AppText>
      </BrandBand>
      <AppText variant="h2">{t('home.categories')}</AppText>
      {categories.isPending ? <LoadingState />
        : categories.isError ? <ErrorState error={categories.error} onRetry={() => void categories.refetch()} />
        : categories.data.items.length === 0 ? <EmptyState message={t('home.noCategories')} />
        : (
          <View style={styles.grid}>
            {categories.data.items.map((c, i) => {
              const colours = tint[i % tint.length]
              return (
                <View key={c.categoryId} style={[styles.tile, { backgroundColor: colours.bg }]}>
                  <AppText variant="bodyStrong" style={{ color: colours.fg }}>{c.name}</AppText>
                </View>
              )
            })}
          </View>
        )}
      <AppText variant="small" tone="muted">{t('mobile.comingSoon')}</AppText>
    </Screen>
  )
}

const styles = StyleSheet.create({
  grid: { flexDirection: 'row', flexWrap: 'wrap', gap: space[3] },
  tile: { width: '47%', minHeight: 88, borderRadius: radius.md, padding: space[4], justifyContent: 'flex-end' },
})
