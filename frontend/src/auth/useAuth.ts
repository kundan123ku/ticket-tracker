import { useContext } from 'react'
import { AuthContext } from './context'
import type { AuthState } from './context'

export function useAuth(): AuthState {
  const auth = useContext(AuthContext)
  if (auth === null) throw new Error('useAuth must be used inside <AuthProvider>')
  return auth
}
