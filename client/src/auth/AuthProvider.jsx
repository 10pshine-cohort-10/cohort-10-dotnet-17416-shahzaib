import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { api, getToken, setSessionExpiredHandler, setToken } from '../api/client'
import { AuthContext } from './context'

export default function AuthProvider({ children }) {
  const [user, setUser] = useState(null)
  const [loading, setLoading] = useState(() => Boolean(getToken()))
  const [error, setError] = useState('')

  // Only the most recent sign in may update the session.
  const attempt = useRef(0)

  const logout = useCallback(() => {
    attempt.current += 1
    setToken(null)
    setUser(null)
  }, [])

  useEffect(() => {
    setSessionExpiredHandler(logout)
    if (!getToken()) return
    api
      .get('/users/me')
      .then(setUser)
      // A 401 already logs out through the handler above. Other failures, such as the
      // server restarting, must not throw away a good session.
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false))
  }, [logout])

  const value = useMemo(() => {
    const signIn = async (path, body) => {
      const current = ++attempt.current
      const result = await api.post(path, body)
      if (current !== attempt.current) return
      setToken(result.token)
      setUser(result.user)
    }
    return {
      user,
      isAdmin: user?.role === 'Admin',
      login: (body) => signIn('/auth/login', body),
      register: (body) => signIn('/auth/register', body),
      logout,
    }
  }, [user, logout])

  if (loading) return <p className="center">Loading…</p>
  if (error && getToken() && !user) {
    return (
      <div className="center">
        <p>{error}</p>
        <button type="button" onClick={() => window.location.reload()}>Try again</button>
      </div>
    )
  }
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
