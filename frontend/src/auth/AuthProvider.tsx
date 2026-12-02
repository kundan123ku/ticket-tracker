import { useCallback, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { login as apiLogin, setAuthToken, setUnauthorizedHandler } from '../api/ticketsApi'
import { AuthContext } from './context'

export function AuthProvider({ children }: { children: ReactNode }) {
  // Only the username is React state. The token itself stays inside the API module.
  const [username, setUsername] = useState<string | null>(null)
  const [sessionExpired, setSessionExpired] = useState(false)

  const logout = useCallback(() => {
    setAuthToken(null)
    setUsername(null)
    setSessionExpired(false)
  }, [])

  const login = useCallback(async (name: string, password: string) => {
    const { access_token } = await apiLogin(name, password) // throws ApiError on failure
    setAuthToken(access_token)
    setUsername(name)
    setSessionExpired(false)
  }, [])

  // If the API says our token is no longer valid, drop back to the logged-out state.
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
