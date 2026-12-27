import { useCallback, useEffect, useMemo, useState } from 'react'
import { api, getToken, setSessionExpiredHandler, setToken } from '../api/client'
import { AuthContext } from './context'

export default function AuthProvider({ children }) {
  const [user, setUser] = useState(null)
  const [loading, setLoading] = useState(() => Boolean(getToken()))

  const logout = useCallback(() => {
    setToken(null)
    setUser(null)
  }, [])

  useEffect(() => {
    setSessionExpiredHandler(logout)
    if (!getToken()) return
    api
      .get('/users/me')
      .then(setUser)
      .catch(logout)
      .finally(() => setLoading(false))
  }, [logout])

  const value = useMemo(() => {
    const signIn = async (path, body) => {
      const result = await api.post(path, body)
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
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
