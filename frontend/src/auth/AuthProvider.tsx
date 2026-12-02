import { useCallback, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { login as apiLogin, setAuthToken, setUnauthorizedHandler } from '../api/ticketsApi'
import { AuthContext } from './context'

export function AuthProvider({ children }: { children: ReactNode }) {
  // the token itself is kept in the api module, not in React state
  const [username, setUsername] = useState<string | null>(null)
  const [sessionExpired, setSessionExpired] = useState(false)

  const logout = useCallback(() => {
    setAuthToken(null)
    setUsername(null)
    setSessionExpired(false)
  }, [])

  const login = useCallback(async (name: string, password: string) => {
    const { access_token } = await apiLogin(name, password)
    setAuthToken(access_token)
    setUsername(name)
    setSessionExpired(false)
  }, [])

  // the server rejected our token: back to logged out
  useEffect(() => {
    setUnauthorizedHandler(() => {
      setAuthToken(null)
      setUsername(null)
      setSessionExpired(true)
    })
    return () => setUnauthorizedHandler(null)
  }, [])

  const value = useMemo(
    () => ({ username, sessionExpired, login, logout }),
    [username, sessionExpired, login, logout],
  )
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
