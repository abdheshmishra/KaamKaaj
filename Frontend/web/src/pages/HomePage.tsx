import { useQuery } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { catalogApi } from '../api/catalog'
import { useMe } from '../auth/useMe'
import styles from '../catalog/Catalog.module.css'
import { priceLine } from '../catalog/price'
import { TextField } from '../components/Form'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'

/**
 * C-02 Home: search and category tiles, for visitors and customers. Recent bookings, quote requests and the
 * unpaid-fee banner join with their steps (5.4, 5.5, Phase 9); notifications with Phase 8.
 */
export function HomePage() {
  const { t } = useTranslation()
  const me = useMe()
  const online = useOnline()
  const [text, setText] = useState('')
  const term = useDebounced(text.trim(), 300)
  const categories = useQuery({ queryKey: ['categories'], queryFn: catalogApi.categories, staleTime: 5 * 60_000 })
  const firstName = me.data?.fullName?.trim().split(/\s+/)[0]

  return (
    <>
      <div className={styles.hero}>
        <h1>{firstName ? t('home.greeting', { name: firstName }) : t('home.title')}</h1>
        <p>{t('home.intro')}</p>
        <div className={styles.search} role="search">
          <TextField label={t('home.searchLabel')} type="search" value={text} onChange={(e) => setText(e.target.value)}
            placeholder={t('home.searchPlaceholder')} disabled={!online}
            helper={online ? undefined : t('home.searchOffline')} />
        </div>
        <ul className={styles.trust}>
          <li>{t('welcome.trust1')}</li>
          <li>{t('welcome.trust2')}</li>
          <li>{t('welcome.trust3')}</li>
        </ul>
      </div>
      {term.length >= 2 ? <SearchResults term={term} /> : (
        <section aria-labelledby="categories-title" className={styles.section}>
          <h2 id="categories-title">{t('home.categories')}</h2>
          {categories.isPending ? <LoadingState /> : categories.isError
            ? <ErrorState error={categories.error} onRetry={() => void categories.refetch()} />
            : categories.data.items.length === 0 ? <EmptyState message={t('home.noCategories')} />
              : (
                <ul className={styles.tiles}>
                  {categories.data.items.map((category) => (
                    <li key={category.categoryId}>
                      <Link className={styles.tile} to={`/categories/${category.categoryId}`}>
                        <span className={styles.icon} aria-hidden="true">
                          {category.icon ? <img src={category.icon.url} alt="" width={32} height={32} /> : category.name.charAt(0)}
                        </span>
                        {category.name}
                      </Link>
                    </li>
                  ))}
                </ul>
              )}
        </section>
      )}
    </>
  )
}

function SearchResults({ term }: { term: string }) {
  const { t, i18n } = useTranslation()
  const results = useQuery({ queryKey: ['catalog-search', term, i18n.language], queryFn: () => catalogApi.search(term) })

  if (results.isPending) return <LoadingState />
  if (results.isError) return <ErrorState error={results.error} onRetry={() => void results.refetch()} />
  const { categories, services } = results.data
  return (
    <section aria-live="polite" className={styles.section}>
      <h2>{t('home.results')}</h2>
      {categories.length + services.length === 0 && <EmptyState message={t('home.noResults', { q: term })} />}
      {categories.length > 0 && (
        <ul className={styles.tiles}>
          {categories.map((c) => (
            <li key={c.categoryId}><Link className={styles.tile} to={`/categories/${c.categoryId}`}>{c.name}</Link></li>
          ))}
        </ul>
      )}
      {services.length > 0 && (
        <ul className={styles.cards}>
          {services.map((s) => (
            <li key={s.serviceId}>
              <Link className={styles.card} to={`/services/${s.serviceId}`}>
                <p className={styles.cardTitle}>{s.name}</p>
                <p className={styles.muted}>{s.categoryName}</p>
                <p className={styles.price}>{priceLine(t, s, i18n.language)}</p>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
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
