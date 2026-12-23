import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { ApiError, newIdempotencyKey } from '../../api/client'
import { moneyApi, type MaskedPayoutAccount, type PayoutItem } from '../../api/payments'
import { useMe } from '../../auth/useMe'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Screen } from '../../components/Screen'
import { Section } from '../../components/Section'
import { SignedInOnly } from '../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../components/States'
import { TextField } from '../../components/TextField'
import { westernDigits } from '../../i18n'
import { errorText, fieldErrorText } from '../../lib/errorText'
import { formatDay, formatDayTime, formatMoney } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'
import { periodRange } from '../../payments/period'
import { color, space } from '../../theme'

const accountKey = ['work', 'payout-account'] as const

export default function PayoutsScreen() {
  return <SignedInOnly><Payouts /></SignedInOnly>
}

/**
 * P-21 Payout details: the payout account (masked; a new one is checked by our team before payouts go to it), the
 * commission owed on cash jobs with settlements, and the weekly payout history.
 */
function Payouts() {
  const { t } = useTranslation()
  const me = useMe()
  const queryClient = useQueryClient()
  if (me.isPending) return <Screen back><LoadingState /></Screen>
  if (me.data?.activeRole === 'CompanyMember') {
    return <Screen back title={t('payouts.title')}><Banner tone="info">{t('money.companyManages')}</Banner></Screen>
  }
  return (
    <Screen back title={t('payouts.title')} onRefresh={() => void queryClient.invalidateQueries({ queryKey: ['work'] })}>
      <AccountCard />
      <CommissionCard />
      <History />
    </Screen>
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
    <Section title={t('payouts.account')} testID="payout-account">
      {saved && <Banner tone="success">{saved.message}</Banner>}
      {saved?.warning && <Banner tone="warning">{saved.warning}</Banner>}
      {!current && !editing && <Banner tone="warning">{t('payouts.noAccount')}</Banner>}
      {view?.lastRejected && !view.pending && (
        <Banner tone="danger">{[t('payouts.rejected', { last: view.lastRejected.accountNumberMasked }), view.lastRejected.rejectionReason].filter(Boolean).join(' ')}</Banner>
      )}
      {view?.active && <AccountView account={view.active} quiet={saved !== null} />}
      {view?.pending && (
        <>
          {view.active && <AppText variant="bodyStrong">{t('payouts.newAccount')}</AppText>}
          <AccountView account={view.pending} quiet={saved !== null} />
          {!saved && <Banner tone="info">{t(view.active ? 'payouts.reviewKeepsOld' : 'payouts.reviewHolds')}</Banner>}
        </>
      )}
      {editing
        ? <AccountForm etag={account.data?.etag ?? null} onCancel={() => setEditing(false)} onSaved={(r) => { setSaved(r); setEditing(false) }} />
        : <Button variant={current ? 'secondary' : 'primary'} label={current ? t('payouts.change') : t('payouts.add')} testID="edit-account"
            onPress={() => { setSaved(null); setEditing(true) }} />}
    </Section>
  )
}

/** `quiet`: just saved — the server's own message already says this. */
function AccountView({ account, quiet = false }: { account: MaskedPayoutAccount; quiet?: boolean }) {
  const { t } = useTranslation()
  return (
    <View style={styles.account}>
      <AppText variant="h2" style={styles.masked}>{account.accountNumberMasked}</AppText>
      <AppText>{account.accountHolderName} · {account.bankOrWalletName}{account.branchName ? `, ${account.branchName}` : ''}</AppText>
      <AppText variant="small" tone="muted">{t(`payouts.accountStatus.${account.status}`, { defaultValue: account.status })}</AppText>
      {account.holderNameMismatch && !quiet && <AppText variant="small" tone="warning">{t('payouts.nameMismatch')}</AppText>}
    </View>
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
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: () => moneyApi.savePayoutAccount({
      method: 'BankTransfer', accountHolderName: form.accountHolderName.trim(), bankOrWalletName: form.bankOrWalletName.trim(),
      branchName: form.branchName.trim(), accountNumber: number,
    }, etag, key.current),
    onSuccess: async (result) => {
      await queryClient.invalidateQueries({ queryKey: accountKey })
      void queryClient.invalidateQueries({ queryKey: ['work', 'earnings-summary'] })
      onSaved({ message: result.message, warning: result.warning })
    },
    onSettled: () => setAsking(false),
  })
  const set = (field: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [field]: value }))
  const err = (field: keyof typeof problems, message: string) =>
    fieldErrorText(t, save.error, field) ?? (touched && problems[field] ? message : undefined)

  return (
    <View style={styles.form}>
      <AppText variant="small" tone="muted">{t('payouts.weeklyNote')}</AppText>
      <TextField label={t('payouts.holder')} value={form.accountHolderName} onChangeText={set('accountHolderName')} autoComplete="off"
        helper={t('payouts.holderHelp')} error={err('accountHolderName', t('payouts.required'))} testID="holder" />
      <TextField label={t('payouts.bank')} value={form.bankOrWalletName} onChangeText={set('bankOrWalletName')} autoComplete="off"
        error={err('bankOrWalletName', t('payouts.required'))} testID="bank" />
      <TextField label={t('payouts.branch')} value={form.branchName} onChangeText={set('branchName')} autoComplete="off" testID="branch" />
      <TextField label={t('payouts.number')} keyboardType="number-pad" value={form.accountNumber} onChangeText={set('accountNumber')}
        autoComplete="off" error={err('accountNumber', t('payouts.numberInvalid'))} testID="account-number" />
      {save.isError && !(save.error instanceof ApiError && save.error.status === 422) && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
      {asking
        ? <ConfirmBox message={t('payouts.sure', { last: number.slice(-4) })} confirmLabel={t('payouts.save')}
            busy={save.isPending} onConfirm={() => save.mutate()} onCancel={() => setAsking(false)} />
        : (
          <>
            <Button label={t('payouts.save')} disabled={!online} testID="save-account"
              onPress={() => { setTouched(true); if (!Object.values(problems).some(Boolean)) setAsking(true) }} />
            <Button variant="secondary" label={t('common.cancel')} onPress={onCancel} />
          </>
        )}
    </View>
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
    <Section title={t('payouts.owedTitle')} testID="commission-owed">
      <AppText variant="h2">{formatMoney(s.cashCommissionOwed, lang)}</AppText>
      <AppText variant="small" tone="muted">{t('payouts.owedNote')}</AppText>
      {s.cashCommissionJobs.length === 0 ? <AppText>{t('payouts.noOwed')}</AppText>
        : s.cashCommissionJobs.map((j) => <Line key={j.bookingNumber} label={j.bookingNumber} value={formatMoney(j.commission, lang)} />)}
      {s.settlements.length > 0 && (
        <>
          <AppText variant="bodyStrong">{t('payouts.settlements')}</AppText>
          {s.settlements.map((x, i) => (
            <Line key={i} value={formatMoney(x.amount, lang)}
              label={[formatDayTime(x.recordedAtUtc, lang), t(`payouts.settledBy.${x.method}`, { defaultValue: x.method }), x.reference].filter(Boolean).join(' · ')} />
          ))}
        </>
      )}
    </Section>
  )
}

function History() {
  const { t } = useTranslation()
  const payouts = useQuery({ queryKey: ['work', 'payouts'], queryFn: moneyApi.payouts })
  return (
    <Section title={t('payouts.history')} testID="payout-history">
      {payouts.isPending ? <LoadingState /> : payouts.isError ? <ErrorState error={payouts.error} onRetry={() => void payouts.refetch()} />
        : payouts.data.items.length === 0 ? <AppText>{t('payouts.none')}</AppText>
          : payouts.data.items.map((p) => <PayoutRow key={p.payoutPublicId} payout={p} />)}
    </Section>
  )
}

function PayoutRow({ payout }: { payout: PayoutItem }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [open, setOpen] = useState(false)
  const detail = useQuery({ queryKey: ['work', 'payout', payout.payoutPublicId], queryFn: () => moneyApi.payout(payout.payoutPublicId), enabled: open })
  const m = (n: number) => formatMoney(n, lang)
  return (
    <Card style={styles.payout}>
      <Pressable accessibilityRole="button" accessibilityState={{ expanded: open }} onPress={() => setOpen((o) => !o)} style={styles.payoutHead}>
        <AppText style={styles.grow}>{t('payouts.week', { from: formatDay(payout.periodStart, lang), to: formatDay(payout.periodEnd, lang) })}</AppText>
        <View style={styles.right}>
          <AppText variant="bodyStrong">{m(payout.amount)}</AppText>
          <AppText variant="caption" tone={payout.status === 'Paid' ? 'success' : payout.status === 'Held' ? 'warning' : 'muted'}>
            {t(`payouts.status.${payout.status}`, { defaultValue: payout.status })}</AppText>
        </View>
      </Pressable>
      {open && (
        <View style={styles.payoutBody}>
          <Line label={t('payouts.gross')} value={m(payout.grossPayable)} />
          {payout.cashCommissionDeducted > 0 && <Line label={t('payouts.cashDeducted')} value={`− ${m(payout.cashCommissionDeducted)}`} />}
          {payout.refundRecoveryDeducted > 0 && <Line label={t('payouts.refundDeducted')} value={`− ${m(payout.refundRecoveryDeducted)}`} />}
          <Line label={t('payouts.netPaid')} value={m(payout.amount)} strong />
          {payout.holdReason && <Banner tone="warning">{t(`payouts.hold.${payout.holdReason}`, { defaultValue: payout.holdReason })}</Banner>}
          {payout.transferReference && (
            <AppText variant="small" tone="muted">{t('payouts.reference', { ref: payout.transferReference })}{payout.accountLast4 ? ` · •••• ${payout.accountLast4}` : ''}</AppText>
          )}
          {detail.isPending ? <LoadingState /> : detail.data && (
            <>
              <AppText variant="bodyStrong">{t('payouts.included')}</AppText>
              {detail.data.lines.map((l) => <Line key={l.bookingNumber} label={l.bookingNumber} value={m(l.net)} />)}
            </>
          )}
        </View>
      )}
    </Card>
  )
}

function Line({ label, value, strong }: { label: string; value: string; strong?: boolean }) {
  return (
    <View style={styles.line}>
      <AppText variant={strong ? 'bodyStrong' : 'body'} style={styles.grow}>{label}</AppText>
      <AppText variant={strong ? 'bodyStrong' : 'body'}>{value}</AppText>
    </View>
  )
}

const styles = StyleSheet.create({
  account: { gap: space[1] },
  masked: { letterSpacing: 2 },
  form: { gap: space[3] },
  line: { flexDirection: 'row', gap: space[3] },
  grow: { flex: 1 },
  payout: { gap: space[2], padding: 0 },
  payoutHead: { flexDirection: 'row', alignItems: 'center', gap: space[3], padding: space[4] },
  right: { alignItems: 'flex-end' },
  payoutBody: { gap: space[2], paddingHorizontal: space[4], paddingBottom: space[4], borderTopWidth: 1, borderTopColor: color.border, paddingTop: space[3] },
})
