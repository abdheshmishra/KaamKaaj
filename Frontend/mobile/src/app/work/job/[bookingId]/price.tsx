import { useQuery } from '@tanstack/react-query'
import { useLocalSearchParams } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { quotesApi } from '../../../../api/quotes'
import { workApi, type BookingQuotePurpose } from '../../../../api/work'
import { Screen } from '../../../../components/Screen'
import { SignedInOnly } from '../../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../../components/States'
import { localDigits } from '../../../../i18n'
import { jobFlashKey } from '../../../../lib/flash'
import { jobKey, jobQuotesKey } from '../../../../work/queryKeys'
import { QuoteNotNow, QuotePage, type QuoteTarget } from '../../../../work/QuotePage'
import { useWorkJob } from '../../../../work/useWorkJob'

export default function BookingPriceScreen() {
  return <SignedInOnly><BookingPrice /></SignedInOnly>
}

/** Which price a booking takes at its current step (server BookingQuoteService). */
const purposeFor: Partial<Record<string, BookingQuotePurpose>> = { Inspection: 'AfterInspection', Arrived: 'Initial', InProgress: 'ExtraWork' }

/** P-12 on a booking: the price after inspecting, the on-site price, extra work, or a new version of one (`?quote=`). */
function BookingPrice() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId, quote } = useLocalSearchParams<{ bookingId: string; quote?: string }>()
  const job = useWorkJob(bookingId, lang)
  const prices = useQuery({ queryKey: jobQuotesKey(bookingId), queryFn: () => quotesApi.bookingQuotes(bookingId) })
  if (job.isPending || prices.isPending) return <Screen back><LoadingState /></Screen>
  if (job.isError) return <Screen back><ErrorState error={job.error} onRetry={() => void job.refetch()} /></Screen>
  if (prices.isError) return <Screen back><ErrorState error={prices.error} onRetry={() => void prices.refetch()} /></Screen>
  const b = job.data
  const thread = prices.data.items.find((q) => q.quoteId === quote)
  const purpose = purposeFor[b.status]
  // The on-site price (Arrived) isn't in allowedActions: the server checks the job is "starting from".
  if (!thread && (!purpose || (b.status !== 'Arrived' && !b.allowedActions.includes('submit-quote')))) return <QuoteNotNow />
  // A new extra-work price answers the member's oldest open note, so it leaves the admin's to-do list.
  const flag = !thread && purpose === 'ExtraWork' ? b.openExtraWorkFlags?.[0] : undefined
  const target: QuoteTarget = {
    heading: thread ? t('jobs.quote.reviseTitle', { n: localDigits(thread.latest.versionNo + 1, lang) }) : t(`jobs.quote.bookingTitle.${purpose}`),
    context: `${b.service.name} · ${b.bookingNumber}${b.customer.firstName ? ` · ${b.customer.firstName}` : ''}${flag ? ` — ${t('jobs.flags.line', { name: flag.flaggedBy ?? t('jobs.flags.member'), note: flag.note })}` : ''}`,
    current: thread?.latest ?? null,
    visitWindow: null,
    flashKey: jobFlashKey(bookingId),
    send: async (input, key) => (thread
      ? (await workApi.reviseQuote(thread.quoteId, input, key)).quote
      : (await workApi.sendBookingQuote(bookingId, { ...input, purpose: purpose!, ...(flag ? { extraWorkFlagId: flag.flagId } : {}) }, key)).quote),
  }
  return <QuotePage target={target} refresh={jobKey(bookingId)} />
}
