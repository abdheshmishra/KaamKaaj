import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useState, type FormEvent } from 'react'
import { Navigate, useNavigate, useSearchParams } from 'react-router'
import { ApiError } from '../api/client'
import { auth } from '../api/endpoints'
import { session, useSession } from '../api/session'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { TextField } from '../components/Field'
import { OfflineBanner } from '../components/States'
import { useOnline } from '../components/useOnline'
import styles from './SignIn.module.css'

/** Only same-site paths are followed after sign-in (never a full URL from the address bar). */
function safeNext(next: string | null): string {
  return next && next.startsWith('/') && !next.startsWith('//') ? next : '/'
}

function useSecondsLeft(untilUtc: string | null): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (!untilUtc) return
    const timer = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [untilUtc])
  return untilUtc ? Math.max(0, Math.ceil((new Date(untilUtc).getTime() - now) / 1000)) : 0
}

function message(error: unknown): string {
  if (!(error instanceof ApiError)) return 'Something went wrong. Please try again.'
  if (error.isNetwork) return "Couldn't reach the server. Check the connection."
  if (error.code === 'INVALID_CREDENTIALS') return 'Email or password is incorrect.'
  if (error.status === 429) {
    const minutes = error.retryAfterSeconds ? Math.ceil(error.retryAfterSeconds / 60) : null
    return minutes ? `Too many attempts. Try again in ${minutes} minute${minutes === 1 ? '' : 's'}.` : 'Too many attempts. Try again later.'
  }
  if (error.code === 'OTP_INVALID') {
    const left = error.details.attemptsRemaining
    return typeof left === 'number' ? `That code is not right. ${left} tries left.` : 'That code is not right.'
  }
  if (error.code === 'OTP_EXPIRED') return 'This code has expired. Send a new one.'
  if (error.code === 'OTP_ATTEMPTS_EXCEEDED') return 'Too many wrong codes. Send a new one.'
  return error.message || 'Something went wrong. Please try again.'
}

/** A-05: staff sign in with work email + password, then the code sent to their phone. */
export function SignInPage() {
  const state = useSession()
  const [params] = useSearchParams()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const online = useOnline()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [challenge, setChallenge] = useState<Schemas['StaffChallengeResponse'] | null>(null)
  const [code, setCode] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const [forgot, setForgot] = useState(false)
  const [touched, setTouched] = useState(false)
  const resendIn = useSecondsLeft(challenge?.resendAvailableAtUtc ?? null)
  const next = safeNext(params.get('next'))

  if (state.status === 'signedIn' && !busy) return <Navigate to={next} replace />

  const emailError = touched && !/^\S+@\S+\.\S+$/.test(email.trim()) ? 'Enter your work email.' : null
  const passwordError = touched && !password ? 'Enter your password.' : null

  async function submitPassword(event: FormEvent) {
    event.preventDefault()
    setTouched(true)
    if (!/^\S+@\S+\.\S+$/.test(email.trim()) || !password) return
    setBusy(true)
    setError(null)
    try {
      setChallenge(await auth.staffLogin(email.trim(), password))
      setPassword('')
    } catch (e) {
      setError(e)
    } finally {
      setBusy(false)
    }
  }

  async function submitCode(event: FormEvent) {
    event.preventDefault()
    if (!challenge || code.trim().length < 4) return
    setBusy(true)
    setError(null)
    try {
      const tokens = await auth.verify(challenge.challengeId!, code.trim())
      queryClient.clear()
      session.signIn(tokens.accessToken!, tokens.accessTokenExpiresAtUtc)
      navigate(next, { replace: true })
    } catch (e) {
      setError(e)
      setBusy(false)
    }
  }

  async function resend() {
    if (!challenge) return
    setError(null)
    try {
      const sent = await auth.resend(challenge.challengeId!)
      setChallenge({ ...challenge, expiresAtUtc: sent.expiresAtUtc, resendAvailableAtUtc: sent.resendAvailableAtUtc })
    } catch (e) {
      setError(e)
    }
  }

  return (
    <div className={styles.page}>
      <OfflineBanner />
      <div className={styles.layout}>
        <section className={styles.side} aria-hidden="true">
          <div className={styles.mark}>W</div>
          <h2>Worker Marketplace</h2>
          <p>Operations console for verification, bookings, cases and payments.</p>
          <ul>
            <li>Every sensitive action asks for a reason</li>
            <li>Everything you do is logged</li>
            <li>You see only what your role allows</li>
          </ul>
        </section>
        <section className={styles.panel}>
          {!challenge ? (
            <form onSubmit={submitPassword} noValidate>
              <p className={styles.eyebrow}>Staff only</p>
              <h1>Staff sign in</h1>
              <div className={styles.fields}>
                <TextField label="Work email" type="email" autoComplete="username" value={email} error={emailError}
                  onChange={(e) => setEmail(e.target.value)} autoFocus />
                <div className={styles.passwordRow}>
                  <TextField label="Password" type={showPassword ? 'text' : 'password'} autoComplete="current-password"
                    value={password} error={passwordError} onChange={(e) => setPassword(e.target.value)} />
                  <button type="button" className={styles.show} onClick={() => setShowPassword((s) => !s)}
                    aria-label={showPassword ? 'Hide password' : 'Show password'}>{showPassword ? 'Hide' : 'Show'}</button>
                </div>
              </div>
              {error ? <p className={styles.error} role="alert">{message(error)}{error instanceof ApiError && error.traceId && !['INVALID_CREDENTIALS'].includes(error.code) ? <small> Reference: {error.traceId}</small> : null}</p> : null}
              <Button type="submit" busy={busy} disabled={!online} className={styles.wide}>Continue</Button>
              {!online && <p className="muted">Needs a connection.</p>}
              <p className="muted">Accounts are created by an administrator.</p>
              <button type="button" className={styles.link} onClick={() => setForgot(true)}>Forgot your password?</button>
              {forgot && <p className={styles.hint}>Ask an administrator with staff management access to reset it.</p>}
            </form>
          ) : (
            <form onSubmit={submitCode} noValidate>
              <p className={styles.eyebrow}>Step 2 of 2</p>
              <h1>Enter the code</h1>
              <p className="muted">Sent to {challenge.maskedPhone}</p>
              <div className={styles.fields}>
                <TextField label="Code" inputMode="numeric" autoComplete="one-time-code" maxLength={8} value={code}
                  onChange={(e) => setCode(e.target.value.replace(/[^0-9०-९]/g, ''))} autoFocus className={styles.code} />
              </div>
              {error ? <p className={styles.error} role="alert">{message(error)}</p> : null}
              <Button type="submit" busy={busy} disabled={!online || code.trim().length < 4} className={styles.wide}>Sign in</Button>
              <div className={styles.row}>
                <button type="button" className={styles.link} onClick={() => { setChallenge(null); setCode(''); setError(null) }}>Back</button>
                <button type="button" className={styles.link} disabled={resendIn > 0 || !online} onClick={resend}>
                  {resendIn > 0 ? `Send a new code in ${resendIn} s` : 'Send a new code'}
                </button>
              </div>
            </form>
          )}
        </section>
      </div>
    </div>
  )
}
