import { createContext } from 'react'

export interface AuthState {
  username: string | null // null = not logged in
  sessionExpired: boolean // true after the server rejected our token
  login: (username: string, password: string) => Promise<void>
  logout: () => void
}

export const AuthContext = createContext<AuthState | null>(null)
