import { useMutation, useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError, newIdempotencyKey } from '../api/client'
import type { QuoteVersion } from '../api/quotes'
import type { QuoteInput } from '../api/work'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { ConfirmBox } from '../components/ConfirmBox'
import { Screen } from '../components/Screen'
import { Section } from '../components/Section'
import { localDigits } from '../i18n'
import { flash } from '../lib/flash'
import { formatMoney } from '../lib/format'
import { useOnline } from '../lib/useOnline'
import { QuoteView } from '../quotes/quoteParts'
import { jobErrorText } from './jobErrorText'
import { QuoteForm } from './QuoteForm'
import { draftProblems, draftToInput, draftTotals, startDraft, type QuoteDraft } from './quoteDraft'

/** What a price screen is pricing, worked out from the request or booking. */
export interface QuoteTarget {
  heading: string
  context: string
  /** The version being changed, if this is a new version of an existing price. */
  current: QuoteVersion | null
  visitWindow: { min: string; max: string } | null
  /** Where to tell "price sent" when going back. */
  flashKey: string
  send: (input: QuoteInput, key: string) => Promise<QuoteVersion>
}

/** P-12 write and send a price, confirm first; then back with "Price sent (version n)". */
export function QuotePage({ target, refresh }: { target: QuoteTarget; refresh: readonly unknown[] }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const queryClient = useQueryClient()
  const [draft, setDraft] = useState<QuoteDraft>(() => startDraft(target.current))
  const [problems, setProblems] = useState<Record<string, string>>({})
  const [confirming, setConfirming] = useState(false)
  const [showCurrent, setShowCurrent] = useState(false)
  const sendKey = useRef(newIdempotencyKey())
  const versionNo = (target.current?.versionNo ?? 0) + 1

  const send = useMutation({
    meta: { blocking: 'mobile.busy.sendingQuote' },
    mutationFn: () => target.send(draftToInput(draft, target.visitWindow !== null), sendKey.current),
    onSuccess: async (version) => {
      await queryClient.invalidateQueries({ queryKey: refresh })
      void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
      flash.set(target.flashKey, { sent: version.versionNo })
      router.back()
    },
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) {
        // Turned down: a corrected price is a new request. After a network error the same key is kept.
        sendKey.current = newIdempotencyKey()
        setProblems(Object.fromEntries(Object.entries(error.fieldErrors).map(([field, codes]) =>
          [field, t(`errors.field.${codes[0]}`, { defaultValue: t('errors.field.INVALID_VALUE') })])))
      }
    },
  })
  const check = () => {
    const found = draftProblems(draft, t, target.visitWindow)
    setProblems(found)
    if (Object.keys(found).length === 0) setConfirming(true)
  }
  const total = Math.max(0, draftTotals(draft).total)

  return (
    <Screen back title={target.heading}>
      <AppText tone="muted">{target.context}</AppText>
      {target.current && (
        <Section>
          <Button variant="link" onPress={() => setShowCurrent(!showCurrent)}
            label={t('jobs.quote.currentVersion', { n: localDigits(target.current.versionNo, lang), money: formatMoney(target.current.total, lang) })} />
          {showCurrent && <QuoteView version={target.current} />}
        </Section>
      )}
      {send.isError && <Banner tone="danger">{jobErrorText(t, send.error)}</Banner>}
      {Object.keys(problems).length > 0 && !send.isError && <Banner tone="danger">{t('apply.error.checkFields')}</Banner>}
      <QuoteForm draft={draft} onChange={setDraft} problems={problems} visitWindow={target.visitWindow} />
      {confirming ? (
        <ConfirmBox busy={send.isPending} confirmLabel={t('jobs.quote.send')}
          message={t('jobs.quote.sendSure', { n: localDigits(versionNo, lang), money: formatMoney(total, lang) })}
          onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <>
          <Button label={t('jobs.quote.send')} disabled={!online} onPress={check} testID="send-quote" />
          {!online && <AppText variant="small" tone="muted">{t('jobs.needsInternet')}</AppText>}
        </>
      )}
    </Screen>
  )
}

/** The price can't be sent now (the job or request moved on). */
export function QuoteNotNow() {
  const { t } = useTranslation()
  return <Screen back><Banner tone="info">{t('jobs.quote.notNow')}</Banner></Screen>
}
