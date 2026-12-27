import { useState } from 'react'
import { Link, Navigate } from 'react-router-dom'
import { useAuth } from '../auth/context'
import Alert from '../components/Alert'

export default function AuthPage({ mode }) {
  const signup = mode === 'signup'
  const { user, login, register } = useAuth()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  // Signing in updates `user`, which performs the redirect to the dashboard.
  if (user) return <Navigate to="/" replace />

  const submit = async (event) => {
    event.preventDefault()
    const fields = Object.fromEntries(new FormData(event.target))
    setError('')
    setBusy(true)
    try {
      await (signup ? register(fields) : login(fields))
    } catch (e) {
      setError(e.message)
      setBusy(false)
    }
  }

  return (
    <form className="card auth" onSubmit={submit}>
      <h1>{signup ? 'Create account' : 'Log in'}</h1>
      <Alert message={error} />
      {signup && (
        <label>
          Full name
          <input name="fullName" required minLength={2} maxLength={100} autoComplete="name" />
        </label>
      )}
      <label>
        Email
        <input name="email" type="email" required autoComplete="email" />
      </label>
      <label>
        Password
        <input
          name="password"
          type="password"
          required
          minLength={signup ? 8 : undefined}
          autoComplete={signup ? 'new-password' : 'current-password'}
        />
      </label>
      <button disabled={busy}>{signup ? 'Sign up' : 'Log in'}</button>
      <p>
        {signup ? 'Already registered? ' : 'No account yet? '}
        <Link to={signup ? '/login' : '/signup'} onClick={() => setError('')}>
          {signup ? 'Log in' : 'Sign up'}
        </Link>
      </p>
    </form>
  )
}
