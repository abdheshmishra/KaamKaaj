import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { ApiError, newIdempotencyKey } from '../../api/client'
import { moneyApi, type MaskedPayoutAccount, type PayoutAccountInput, type PayoutItem } from '../../api/payments'
import { useMe } from '../../auth/useMe'
import { Button } from '../../components/Button'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner, TextField } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { errorText, fieldErrorText } from '../../components/errorText'
import { ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatDay, formatDayTime } from '../../format/dates'
import { formatMoney } from '../../format/format'
import { westernDigits } from '../../i18n'
import card from '../../booking/BookingDetail.module.css'
import styles from './Money.module.css'
import { periodRange } from './period'

const accountKey = ['work', 'payout-account'] as const

/**
 * P-21 Payout details: the payout account (masked; a new one is checked by our team before payouts go to it), the
 * commission owed on cash jobs with settlements, and the weekly payout history with the bookings each one paid.
 */
export function PayoutsPage() {
  const { t } = useTranslation()
  const me = useMe()
  if (me.isPending) return <LoadingState />
  if (me.data?.activeRole === 'CompanyMember') {
    return (<><h1>{t('payouts.title')}</h1><Banner tone="info">{t('money.companyManages')}</Banner></>)
  }
  return (
    <>
      <p><Link className={formStyles.helper} to="/work/earnings">{t('payouts.backToEarnings')}</Link></p>
      <h1>{t('payouts.title')}</h1>
      <AccountCard />
      <CommissionCard />
      <History />
    </>
  )
}

function AccountCard() {
  const { t } = useTranslation()
  const account = useQuery({
    queryKey: accountKey,
    queryFn: async () => {
      try {
        return await moneyApi.payoutAccount()
      } catch (error) {
        if (error instanceof ApiError && error.status === 404) return null // none added yet
        throw error
      }
    },
  })
  const [editing, setEditing] = useState(false)
  const [saved, setSaved] = useState<{ message: string; warning: string | null } | null>(null)

  if (account.isPending) return <LoadingState />
  if (account.isError) return <ErrorState error={account.error} onRetry={() => void account.refetch()} />
  const view = account.data?.data ?? null
  const current = view?.pending ?? view?.active ?? null

  return (
    <section className={card.card} aria-labelledby="account-title">
      <h2 id="account-title">{t('payouts.account')}</h2>
      {saved && <Banner tone="success">{saved.message}</Banner>}
      {saved?.warning && <Banner tone="warning">{saved.warning}</Banner>}
      {!current && !editing && <Banner tone="warning">{t('payouts.noAccount')}</Banner>}
      {view?.lastRejected && !view.pending && (
        <Banner tone="danger">{t('payouts.rejected', { last: view.lastRejected.accountNumberMasked })}
          {view.lastRejected.rejectionReason && <> {view.lastRejected.rejectionReason}</>}</Banner>
      )}
      {view?.active && <AccountView account={view.active} quiet={saved !== null} />}
      {view?.pending && (
        <>
          {view.active && <h3>{t('payouts.newAccount')}</h3>}
          <AccountView account={view.pending} quiet={saved !== null} />
          {!saved && <Banner tone="info">{t(view.active ? 'payouts.reviewKeepsOld' : 'payouts.reviewHolds')}</Banner>}
        </>
      )}
      {editing ? (
        <AccountForm etag={account.data?.etag ?? null} onCancel={() => setEditing(false)}
          onSaved={(result) => { setSaved(result); setEditing(false) }} />
      ) : (
        <Button variant={current ? 'secondary' : 'primary'} onClick={() => { setSaved(null); setEditing(true) }}>
          {current ? t('payouts.change') : t('payouts.add')}</Button>
      )}
    </section>
  )
}

/** `quiet`: just saved — the server's own message already says this. */
function AccountView({ account, quiet = false }: { account: MaskedPayoutAccount; quiet?: boolean }) {
  const { t } = useTranslation()
  return (
    <div className={styles.account}>
      <span className={styles.masked}>{account.accountNumberMasked}</span>
      <span>{account.accountHolderName} · {account.bankOrWalletName}{account.branchName ? `, ${account.branchName}` : ''}</span>
      <span className={formStyles.helper}>{t(`payouts.accountStatus.${account.status}`, { defaultValue: account.status })}</span>
      {account.holderNameMismatch && !quiet && <span className={formStyles.helper}>{t('payouts.nameMismatch')}</span>}
    </div>
  )
}

function AccountForm({ etag, onCancel, onSaved }: {
  etag: string | null
  onCancel: () => void
  onSaved: (result: { message: string; warning: string | null }) => void
}) {
  const { t } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [form, setForm] = useState({ accountHolderName: '', bankOrWalletName: '', branchName: '', accountNumber: '' })
  const [touched, setTouched] = useState(false)
  const [asking, setAsking] = useState(false)
  const key = useRef(newIdempotencyKey())
  const number = westernDigits(form.accountNumber).replace(/\s/g, '')
  const problems = {
    accountHolderName: !form.accountHolderName.trim(),
    bankOrWalletName: !form.bankOrWalletName.trim(),
    accountNumber: !/^\d{6,20}$/.test(number),
  }
  const save = useMutation({
    mutationFn: () => {
      const input: PayoutAccountInput = {
        method: 'BankTransfer', accountHolderName: form.accountHolderName.trim(), bankOrWalletName: form.bankOrWalletName.trim(),
        branchName: form.branchName.trim(), accountNumber: number,
      }
      return moneyApi.savePayoutAccount(input, etag, key.current)
    },
    onSuccess: async (result) => {
      await queryClient.invalidateQueries({ queryKey: accountKey })
      void queryClient.invalidateQueries({ queryKey: ['work', 'earnings-summary'] })
      onSaved({ message: result.message, warning: result.warning })
    },
    onSettled: () => setAsking(false),
  })
  const set = (field: keyof typeof form) => (e: { target: { value: string } }) => setForm((f) => ({ ...f, [field]: e.target.value }))
  const err = (field: keyof typeof problems, message: string) =>
    fieldErrorText(t, save.error, field) ?? (touched && problems[field] ? message : undefined)

  return (
    <form className={formStyles.form} noValidate onSubmit={(e) => {
      e.preventDefault()
      setTouched(true)
      if (!Object.values(problems).some(Boolean)) setAsking(true)
    }}>
      <p className={formStyles.helper}>{t('payouts.weeklyNote')}</p>
      <TextField label={t('payouts.holder')} value={form.accountHolderName} onChange={set('accountHolderName')} autoComplete="off"
        helper={t('payouts.holderHelp')} error={err('accountHolderName', t('payouts.required'))} />
      <TextField label={t('payouts.bank')} value={form.bankOrWalletName} onChange={set('bankOrWalletName')} autoComplete="off"
        error={err('bankOrWalletName', t('payouts.required'))} />
      <TextField label={t('payouts.branch')} value={form.branchName} onChange={set('branchName')} autoComplete="off" />
      <TextField label={t('payouts.number')} inputMode="numeric" value={form.accountNumber} onChange={set('accountNumber')}
        autoComplete="off" error={err('accountNumber', t('payouts.numberInvalid'))} />
      {save.isError && !(save.error instanceof ApiError && save.error.status === 422) && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
      {asking ? (
        <ConfirmBox message={t('payouts.sure', { last: number.slice(-4) })} confirmLabel={t('payouts.save')}
          busy={save.isPending} onConfirm={() => save.mutate()} onCancel={() => setAsking(false)} />
      ) : (
        <div style={{ display: 'flex', gap: 'var(--space-3)', flexWrap: 'wrap' }}>
          <Button type="submit" disabled={!online}>{t('payouts.save')}</Button>
          <Button variant="secondary" onClick={onCancel}>{t('common.cancel')}</Button>
        </div>
      )}
    </form>
  )
}

function CommissionCard() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { from, to } = periodRange('thisMonth')
  const summary = useQuery({ queryKey: ['work', 'earnings-summary', from, to, lang], queryFn: () => moneyApi.summary(from, to) })
  if (summary.isPending) return <LoadingState />
  if (summary.isError) return <ErrorState error={summary.error} onRetry={() => void summary.refetch()} />
  const s = summary.data
  return (
    <section className={card.card} aria-labelledby="owed-title">
      <h2 id="owed-title">{t('payouts.owedTitle')}</h2>
      <p className={styles.masked}>{formatMoney(s.cashCommissionOwed, lang)}</p>
      <p className={formStyles.helper}>{t('payouts.owedNote')}</p>
      {s.cashCommissionJobs.length === 0 ? <p>{t('payouts.noOwed')}</p> : (
        <ul className={styles.rows}>
          {s.cashCommissionJobs.map((j) => <li key={j.bookingNumber}><span>{j.bookingNumber}</span><span>{formatMoney(j.commission, lang)}</span></li>)}
        </ul>
      )}
      {s.settlements.length > 0 && (
        <>
          <h3>{t('payouts.settlements')}</h3>
          <ul className={styles.rows}>
            {s.settlements.map((x, i) => (
              <li key={i}><span>{formatDayTime(x.recordedAtUtc, lang)} · {t(`payouts.settledBy.${x.method}`, { defaultValue: x.method })}
                {x.reference && <> · {x.reference}</>}</span><span>{formatMoney(x.amount, lang)}</span></li>
            ))}
          </ul>
        </>
      )}
    </section>
  )
}

function History() {
  const { t } = useTranslation()
  const payouts = useQuery({ queryKey: ['work', 'payouts'], queryFn: moneyApi.payouts })
  return (
    <section aria-labelledby="history-title">
      <h2 id="history-title">{t('payouts.history')}</h2>
      {payouts.isPending ? <LoadingState /> : payouts.isError ? <ErrorState error={payouts.error} onRetry={() => void payouts.refetch()} />
        : payouts.data.items.length === 0 ? <p>{t('payouts.none')}</p> : (
          <ul className={styles.list}>{payouts.data.items.map((p) => <PayoutRow key={p.payoutPublicId} payout={p} />)}</ul>
        )}
    </section>
  )
}

function PayoutRow({ payout }: { payout: PayoutItem }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [open, setOpen] = useState(false)
  const detail = useQuery({ queryKey: ['work', 'payout', payout.payoutPublicId], queryFn: () => moneyApi.payout(payout.payoutPublicId), enabled: open })
  const m = (n: number) => formatMoney(n, lang)
  return (
    <li>
      <details className={styles.payout} onToggle={(e) => setOpen((e.target as HTMLDetailsElement).open)}>
        <summary>
          <span>{t('payouts.week', { from: formatDay(payout.periodStart, lang), to: formatDay(payout.periodEnd, lang) })}</span>
          <span><strong>{m(payout.amount)}</strong> · <span className={payout.status === 'Paid' ? styles.included : payout.status === 'Held' ? styles.held : undefined}>
            {t(`payouts.status.${payout.status}`, { defaultValue: payout.status })}</span></span>
        </summary>
        <div className={styles.payoutBody}>
          <ul className={styles.rows}>
            <li><span>{t('payouts.gross')}</span><span>{m(payout.grossPayable)}</span></li>
            {payout.cashCommissionDeducted > 0 && <li><span>{t('payouts.cashDeducted')}</span><span className={styles.minus}>− {m(payout.cashCommissionDeducted)}</span></li>}
            {payout.refundRecoveryDeducted > 0 && <li><span>{t('payouts.refundDeducted')}</span><span className={styles.minus}>− {m(payout.refundRecoveryDeducted)}</span></li>}
            <li><strong>{t('payouts.netPaid')}</strong><strong>{m(payout.amount)}</strong></li>
          </ul>
          {payout.holdReason && <Banner tone="warning">{t(`payouts.hold.${payout.holdReason}`, { defaultValue: payout.holdReason })}</Banner>}
          {payout.transferReference && <p className={formStyles.helper}>{t('payouts.reference', { ref: payout.transferReference })}
            {payout.accountLast4 && <> · •••• {payout.accountLast4}</>}</p>}
          {open && (detail.isPending ? <LoadingState /> : detail.data && (
            <>
              <h3>{t('payouts.included')}</h3>
              <ul className={styles.rows}>{detail.data.lines.map((l) => <li key={l.bookingNumber}><span>{l.bookingNumber}</span><span>{m(l.net)}</span></li>)}</ul>
            </>
          ))}
        </div>
      </details>
    </li>
  )
}
