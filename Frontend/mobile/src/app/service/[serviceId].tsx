import { useQuery } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { catalogApi } from '../../api/catalog'
import { priceExplained } from '../../catalog/price'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { useSession } from '../../api/session'
import { signInReturn } from '../../booking/draft'
import { Screen } from '../../components/Screen'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { formatMoney } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'

/**
 * C-04 Service detail: how the price works, what's included, the visit fee in the admin's own words (FR-CAT-005),
 * cancellation and pay-after-work notes. "Book now" starts a booking; "Get quotes" asks providers for prices (a visitor
 * signs in first and comes back to the form).
 */
export default function ServiceScreen() {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const { serviceId } = useLocalSearchParams<{ serviceId: string }>()
  const service = useQuery({ queryKey: ['service', serviceId, i18n.language], queryFn: () => catalogApi.service(serviceId) })
  const s = service.data
  const canBook = s?.isActive && s.bookingMode !== 'Quotation'
  const canQuote = s?.isActive && s.bookingMode !== 'FixedPrice'
  const signedIn = useSession().status === 'signedIn'
  function getQuotes() {
    const form = `/quote/${s!.serviceId}` as const
    if (signedIn) return router.push(form)
    signInReturn.set(form)
    router.push('/sign-in')
  }

  return (
    <Screen back title={s?.name}
      footer={canBook || canQuote ? (
        <>
          {canBook && <Button label={t('service.bookNow')} disabled={!online} onPress={() => router.push(`/book/${s!.serviceId}`)} testID="book-now" />}
          {canQuote && <Button variant={canBook ? 'secondary' : 'primary'} label={t('service.getQuotes')} disabled={!online}
            onPress={getQuotes} testID="get-quotes" />}
          {!online && <AppText variant="small" tone="muted">{t('service.offline')}</AppText>}
        </>
      ) : undefined}>
      {service.isPending ? <LoadingState />
        : service.isError ? <ErrorState error={service.error} onRetry={() => void service.refetch()} />
        : !s!.isActive ? (
          <EmptyState message={t('service.inactive')}
            action={{ label: t('service.otherServices'), onPress: () => router.replace(`/category/${s!.category.categoryId}`) }} />
        ) : (
          <>
            {s!.description && <AppText>{s!.description}</AppText>}
            <Card>
              <AppText variant="h2">{t('service.howPrice')}</AppText>
              <AppText>{priceExplained(t, s!, i18n.language)}</AppText>
            </Card>
            {s!.whatsIncluded && (
              <Card>
                <AppText variant="h2">{t('service.included')}</AppText>
                <AppText>{s!.whatsIncluded}</AppText>
              </Card>
            )}
            {s!.visitFee !== null && (
              <Card>
                <AppText variant="h2">{t('service.visitFee')}</AppText>
                <AppText variant="bodyStrong" tone="primary">{formatMoney(s!.visitFee, i18n.language)}</AppText>
                {s!.feeDisclosure && <AppText>{s!.feeDisclosure}</AppText>}
              </Card>
            )}
            <Card>
              <AppText variant="h2">{t('service.cancellation')}</AppText>
              <AppText>{t('service.cancellationText')}</AppText>
              <AppText>{t('service.payAfter')}</AppText>
            </Card>
          </>
        )}
    </Screen>
  )
}
