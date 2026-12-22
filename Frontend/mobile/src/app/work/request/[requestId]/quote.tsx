import { useQuery } from '@tanstack/react-query'
import { useLocalSearchParams } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { workApi } from '../../../../api/work'
import { Screen } from '../../../../components/Screen'
import { SignedInOnly } from '../../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../../components/States'
import { localDigits } from '../../../../i18n'
import { workRequestFlashKey } from '../../../../lib/flash'
import { addDays, nepalDateOf, nepalToday } from '../../../../lib/format'
import { maxValidDays } from '../../../../work/quoteDraft'
import { requestKey } from '../../../../work/queryKeys'
import { QuoteNotNow, QuotePage, type QuoteTarget } from '../../../../work/QuotePage'

export default function RequestQuoteScreen() {
  return <SignedInOnly><RequestQuote /></SignedInOnly>
}

/** P-12 for a quote request: the first price (with a proposed visit time) or a new version of it. */
function RequestQuote() {
  const { t, i18n } = useTranslation()
  const { requestId } = useLocalSearchParams<{ requestId: string }>()
  const request = useQuery({ queryKey: [...requestKey(requestId), i18n.language], queryFn: () => workApi.request(requestId) })
  if (request.isPending) return <Screen back><LoadingState /></Screen>
  if (request.isError) return <Screen back><ErrorState error={request.error} onRetry={() => void request.refetch()} /></Screen>
  const r = request.data
  const current = r.myResponse.quote
  const revising = current !== null && r.allowedActions.includes('revise-quote')
  if (!revising && !r.allowedActions.includes('submit-quote')) return <QuoteNotNow />
  const today = nepalToday()
  const target: QuoteTarget = {
    heading: revising ? t('jobs.quote.reviseTitle', { n: localDigits(current.versionNo + 1, i18n.language) }) : t('jobs.quote.newTitle'),
    context: `${r.service.name} · ${t('work.area', { municipality: r.area.municipality, ward: r.area.wardNo })}${r.customer.firstName ? ` · ${r.customer.firstName}` : ''}`,
    current: revising ? current : null,
    visitWindow: {
      min: r.preferredFromUtc && nepalDateOf(r.preferredFromUtc) > today ? nepalDateOf(r.preferredFromUtc) : today,
      max: r.preferredToUtc ? nepalDateOf(r.preferredToUtc) : addDays(today, maxValidDays),
    },
    flashKey: workRequestFlashKey(requestId),
    send: async (input, key) => (revising ? (await workApi.reviseQuote(current.quoteId, input, key)).quote : workApi.sendQuote(requestId, input, key)),
  }
  return <QuotePage target={target} refresh={requestKey(requestId)} />
}
