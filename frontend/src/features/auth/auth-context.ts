import { createContext, useContext } from 'react'
import type { SessionResponse, SignedInUser } from './api'

export type AuthState =
  { status: 'loading' } | { status: 'signedOut' } | { status: 'signedIn'; user: SignedInUser }

export interface AuthContextValue {
  state: AuthState
  /** Stores a new session (after sign-in or activation). */
  completeSignIn: (session: SessionResponse) => void
  signOut: () => Promise<void>
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used inside AuthProvider')
  }
  return context
}
