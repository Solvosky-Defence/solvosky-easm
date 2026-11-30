import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { configureApiAuth } from '../../lib/api/client'
import { hasSessionCookie, refreshSession, signOut as apiSignOut } from './api'
import type { SessionResponse } from './api'
import { AuthContext } from './auth-context'
import type { AuthState } from './auth-context'

/**
 * Session state for the SPA (foundation 15 → "Auth"). The access token is held in memory only; after a page
 * reload the session is restored from the httpOnly refresh cookie. Nothing secret is written to storage.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  // Without the session cookie there is nothing to restore, so start signed out instead of loading.
  const [state, setState] = useState<AuthState>(() =>
    hasSessionCookie() ? { status: 'loading' } : { status: 'signedOut' },
  )
  const accessToken = useRef<string | null>(null)

  const apply = useCallback((session: SessionResponse) => {
    accessToken.current = session.accessToken
    setState({ status: 'signedIn', user: session.user })
  }, [])

  const clear = useCallback(() => {
    accessToken.current = null
    queryClient.clear() // never show one user's cached data to the next
    setState({ status: 'signedOut' })
  }, [queryClient])

  useEffect(() => {
    configureApiAuth({
      getAccessToken: () => accessToken.current,
      refresh: async () => {
        try {
          const session = await refreshSession()
          apply(session)
          return session.accessToken
        } catch {
          return null
        }
      },
      onSessionEnded: clear,
    })

    if (!hasSessionCookie()) return

    refreshSession()
      .then(apply)
      .catch(() => setState({ status: 'signedOut' }))
  }, [apply, clear])

  const signOut = useCallback(async () => {
    try {
      await apiSignOut()
    } finally {
      clear()
    }
  }, [clear])

  const value = useMemo(() => ({ state, completeSignIn: apply, signOut }), [state, apply, signOut])

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
