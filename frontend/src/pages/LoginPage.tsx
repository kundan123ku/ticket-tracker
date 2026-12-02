import { useState } from 'react'
import type { FormEvent } from 'react'
import { errorMessage } from '../api/ticketsApi'
import { useAuth } from '../auth/useAuth'

/** `onDone` is called after a successful login, or when the user goes back. */
export function LoginPage({ onDone }: { onDone: () => void }) {
  const { login } = useAuth()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [submitted, setSubmitted] = useState(false) // show "required" errors only after the first submit
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setSubmitted(true)
    if (username.trim() === '' || password === '') return

    setSaving(true)
    setError(null)
    try {
      await login(username.trim(), password)
      onDone()
    } catch (e) {
      setError(errorMessage(e)) // "Incorrect username or password" for a 401
      setSaving(false)
    }
  }

  return (
    <main className="login">
      <h1>Log in</h1>
      <form className="create-form" onSubmit={handleSubmit} noValidate>
        <fieldset disabled={saving}>
          <label>
            Username
            <input
              autoComplete="username"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              aria-invalid={submitted && username.trim() === ''}
            />
          </label>
          {submitted && username.trim() === '' && <p className="field-error">Username is required.</p>}

          <label>
            Password
            <input
              type="password"
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              aria-invalid={submitted && password === ''}
            />
          </label>
          {submitted && password === '' && <p className="field-error">Password is required.</p>}

          {error && (
            <p className="field-error" role="alert">
              {error}
            </p>
          )}
          <div className="row">
            <button type="submit" className="primary">
              {saving ? 'Logging in…' : 'Log in'}
            </button>
            <button type="button" onClick={onDone}>
              Back to tickets
            </button>
          </div>
        </fieldset>
      </form>
    </main>
  )
}
