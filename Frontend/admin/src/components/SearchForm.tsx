import { useState, type FormEvent } from 'react'
import { Button } from './Button'
import styles from './Screens.module.css'
import { useOnline } from './useOnline'

/** Name / phone / number search: at least 2 characters; the text stays in memory, not in the address. */
export function SearchForm({ placeholder, label, onSearch }: { placeholder: string; label: string; onSearch: (text: string) => void }) {
  const online = useOnline()
  const [text, setText] = useState('')
  const [error, setError] = useState<string | null>(null)

  function submit(event: FormEvent) {
    event.preventDefault()
    const value = text.trim()
    if (value && value.length < 2) {
      setError('Type at least 2 characters.')
      return
    }
    setError(null)
    onSearch(value)
  }

  return (
    <form className={styles.search} onSubmit={submit} role="search">
      <input type="search" placeholder={placeholder} value={text} onChange={(e) => setText(e.target.value)} aria-label={label}
        aria-invalid={!!error} aria-describedby={error ? 'search-error' : undefined} />
      <Button type="submit" small variant="secondary" disabled={!online}>Search</Button>
      {error && <small id="search-error" className={styles.filterError} role="alert">{error}</small>}
    </form>
  )
}
