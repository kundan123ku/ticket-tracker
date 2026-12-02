import { useState } from 'react'
import { useAuth } from './auth/useAuth'
import { LoginPage } from './pages/LoginPage'
import { TicketListPage } from './pages/TicketListPage'

function App() {
  const { username } = useAuth()
  const [showLogin, setShowLogin] = useState(false)

  // Anyone can read the list; the login page only opens when asked for.
  if (showLogin && username === null) return <LoginPage onDone={() => setShowLogin(false)} />
  return <TicketListPage onLoginClick={() => setShowLogin(true)} />
}

export default App
