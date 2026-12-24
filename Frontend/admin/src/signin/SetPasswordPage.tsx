import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError } from '../api/client'
import { auth } from '../api/endpoints'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { TextField } from '../components/Field'
import { LoadingState } from '../components/States'
import styles from './SignIn.module.css'

/** A-05 set-password step, opened from the set-up or reset email link. The link never signs anyone in. */
export function SetPasswordPage() {
  const { token = '' } = useParams()
  const link = useQuery({ queryKey: ['password-link', token], queryFn: () => auth.checkLink(token), retry: false })
  const [password, setPassword] = useState('')
  const [repeat, setRepeat] = useState('')
  const [busy, setBusy] = useState(false)
  const [done, setDone] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const [touched, setTouched] = useState(false)
  const min = link.data?.passwordMinLength ?? 12

  const tooShort = touched && password.length < min ? `Use at least ${min} characters.` : null
  const mismatch = touched && repeat !== password ? "The passwords don't match." : null

  async function submit(event: FormEvent) {
    event.preventDefault()
    setTouched(true)
    if (password.length < min || repeat !== password) return
    setBusy(true)
    setError(null)
    try {
      await auth.setPassword(token, password)
      setDone(true)
    } catch (e) {
      setError(e)
    } finally {
      setBusy(false)
    }
  }

  const invalid = link.error instanceof ApiError && link.error.status === 404
  return (
    <div className={styles.page}>
      <div className={styles.single}>
        <section className={styles.panel}>
          {link.isLoading && <LoadingState rows={3} />}
          {invalid && (
            <>
              <h1>This link can't be used</h1>
              <p className="muted">This link is invalid or has expired. Ask an administrator to send a new one.</p>
              <Link to="/sign-in" className={buttonClass('secondary')}>Go to sign in</Link>
            </>
          )}
          {link.error && !invalid && <p className={styles.error} role="alert">Couldn't check this link. Reload the page to try again.</p>}
          {link.data && !done && (
            <form onSubmit={submit} noValidate>
              <p className={styles.eyebrow}>{link.data.purpose === 'SetUp' ? 'Welcome' : 'Password reset'}</p>
              <h1>{link.data.purpose === 'SetUp' ? 'Set your password' : 'Choose a new password'}</h1>
              <p className="muted">For {link.data.maskedEmail}</p>
              <div className={styles.fields}>
                <TextField label="New password" type="password" autoComplete="new-password" value={password}
                  error={tooShort} hint={`At least ${min} characters.`} onChange={(e) => setPassword(e.target.value)} autoFocus />
                <TextField label="Repeat the password" type="password" autoComplete="new-password" value={repeat}
                  error={mismatch} onChange={(e) => setRepeat(e.target.value)} />
              </div>
              {error ? <p className={styles.error} role="alert">{error instanceof ApiError && error.status === 404 ? 'This link is invalid or has expired. Ask an administrator to send a new one.' : 'Couldn\'t save the password. Please try again.'}</p> : null}
              <Button type="submit" busy={busy} className={styles.wide}>Save password</Button>
            </form>
          )}
          {done && (
            <>
              <h1>Password saved</h1>
              <p className="muted">Sign in with your work email, this password and the code sent to your phone.</p>
              <Link to="/sign-in" className={buttonClass()}>Go to sign in</Link>
            </>
          )}
        </section>
      </div>
    </div>
  )
}
