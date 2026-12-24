import { useQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { ChevronRight, Search } from 'lucide-react-native'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, TextInput, View } from 'react-native'
import { catalogApi } from '../../api/catalog'
import { RestrictedNotice } from '../../account/RestrictedNotice'
import { useMe } from '../../auth/useMe'
import { priceLine } from '../../catalog/price'
import { AppText } from '../../components/AppText'
import { BrandBand } from '../../components/BrandBand'
import { Bell } from '../../notifications/Bell'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../lib/useOnline'
import { color, fontFamily, radius, space, tint, touchTarget } from '../../theme'

/** C-02 Home: greeting band, service search, and the categories as coloured tiles. */
export default function CustomerHome() {
  const { t, i18n } = useTranslation()
  const me = useMe()
  const online = useOnline()
  const [text, setText] = useState('')
  const q = useDebounced(text.trim(), 300)
  const categories = useQuery({ queryKey: ['categories', i18n.language], queryFn: catalogApi.categories })
  const search = useQuery({
    queryKey: ['catalog-search', q, i18n.language], queryFn: () => catalogApi.search(q), enabled: q.length >= 2,
  })
  const firstName = me.data?.fullName?.split(' ')[0]

  return (
    <Screen onRefresh={() => void categories.refetch()} refreshing={categories.isRefetching}>
      <BrandBand>
        <View style={styles.bell}><Bell /></View>
        <AppText variant="display" tone="onPrimary" style={styles.besideBell}>{firstName ? t('home.greeting', { name: firstName }) : t('home.title')}</AppText>
        <AppText tone="onPrimary">{t('home.intro')}</AppText>
      </BrandBand>
      <RestrictedNotice />

      <View style={styles.search}>
        <Search color={color.textMuted} size={20} />
        <TextInput value={text} onChangeText={setText} placeholder={t('home.searchPlaceholder')} accessibilityLabel={t('home.searchLabel')}
          placeholderTextColor={color.textMuted} returnKeyType="search" testID="search" maxFontSizeMultiplier={1.3}
          style={[styles.searchInput, { fontFamily: i18n.language === 'ne' ? fontFamily.neRegular : fontFamily.regular }]} />
      </View>

      {q.length >= 2 ? (
        <View style={styles.list}>
          <AppText variant="h2">{t('home.results')}</AppText>
          {!online && !search.data ? <AppText tone="muted">{t('home.searchOffline')}</AppText>
            : search.isPending ? <LoadingState />
            : search.isError ? <ErrorState error={search.error} onRetry={() => void search.refetch()} />
            : search.data.services.length === 0 && search.data.categories.length === 0
              ? <EmptyState message={t('home.noResults', { q })} />
              : (
                <>
                  {search.data.categories.map((c) => (
                    <Row key={c.categoryId} title={c.name} onPress={() => router.push(`/category/${c.categoryId}`)} />
                  ))}
                  {search.data.services.map((s) => (
                    <Row key={s.serviceId} title={s.name} detail={`${s.categoryName} · ${priceLine(t, s, i18n.language)}`}
                      onPress={() => router.push(`/service/${s.serviceId}`)} />
                  ))}
                </>
              )}
        </View>
      ) : (
        <>
          <AppText variant="h2">{t('home.categories')}</AppText>
          {categories.isPending ? <LoadingState />
            : categories.isError ? <ErrorState error={categories.error} onRetry={() => void categories.refetch()} />
            : categories.data.items.length === 0 ? <EmptyState message={t('home.noCategories')} />
            : (
              <View style={styles.grid}>
                {categories.data.items.map((c, i) => {
                  const colours = tint[i % tint.length]
                  return (
                    <Pressable key={c.categoryId} accessibilityRole="button" testID={`category-${i}`}
                      onPress={() => router.push(`/category/${c.categoryId}`)}
                      style={({ pressed }) => [styles.tile, { backgroundColor: colours.bg }, pressed && styles.pressed]}>
                      <View style={[styles.letter, { backgroundColor: colours.fg }]}>
                        <AppText variant="bodyStrong" tone="onPrimary">{c.name.charAt(0)}</AppText>
                      </View>
                      <AppText variant="bodyStrong" style={{ color: colours.fg }}>{c.name}</AppText>
                    </Pressable>
                  )
                })}
              </View>
            )}
        </>
      )}
    </Screen>
  )
}

function Row({ title, detail, onPress }: { title: string; detail?: string; onPress: () => void }) {
  return (
    <Pressable accessibilityRole="button" onPress={onPress}>
      {({ pressed }) => (
        <Card style={[styles.row, pressed && styles.pressed]}>
          <View style={{ flex: 1, gap: 2 }}>
            <AppText variant="bodyStrong">{title}</AppText>
            {detail && <AppText variant="small" tone="muted">{detail}</AppText>}
          </View>
          <ChevronRight color={color.textMuted} size={20} />
        </Card>
      )}
    </Pressable>
  )
}

function useDebounced(value: string, ms: number): string {
  const [debounced, setDebounced] = useState(value)
  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), ms)
    return () => clearTimeout(timer)
  }, [value, ms])
  return debounced
}

const styles = StyleSheet.create({
  bell: { position: 'absolute', top: space[4], right: space[4], zIndex: 1 },
  besideBell: { paddingRight: 52 },
  search: { flexDirection: 'row', alignItems: 'center', gap: space[2], minHeight: touchTarget + 4, paddingHorizontal: space[3],
    borderRadius: radius.md, borderWidth: 1, borderColor: color.borderStrong, backgroundColor: color.surface },
  searchInput: { flex: 1, minWidth: 0, fontSize: 16, color: color.text, paddingVertical: space[2] },
  list: { gap: space[3] },
  grid: { flexDirection: 'row', flexWrap: 'wrap', justifyContent: 'space-between', rowGap: space[3] },
  tile: { width: '48.5%', minHeight: 104, borderRadius: radius.md, padding: space[4], justifyContent: 'space-between', gap: space[2] },
  letter: { width: 36, height: 36, borderRadius: 18, alignItems: 'center', justifyContent: 'center' },
  row: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  pressed: { opacity: 0.8 },
})
