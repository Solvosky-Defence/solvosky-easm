import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { LoadingState } from '../../components/feedback/States'
import { useAuth } from './auth-context'

/**
 * Route guard (foundation 15). Convenience only – the API enforces every permission itself.
 * - "admin": the Super Admin CPanel, needs a session started on the CPanel login.
 * - "workspace": customer users; Super Admins may also open it (organisation switching, SRS FR-ROLE-03).
 */
export function RequireSession({
  area,
  children,
}: {
  area: 'admin' | 'workspace'
  children: ReactNode
}) {
  const { state } = useAuth()
  const location = useLocation()

  if (state.status === 'loading') {
    return (
      <div className="grid min-h-screen place-items-center bg-background">
        <LoadingState label="Checking your session…" />
      </div>
    )
  }

  const loginPath = area === 'admin' ? '/admin/login' : '/login'
  if (state.status === 'signedOut') {
    return <Navigate to={loginPath} replace state={{ from: location.pathname }} />
  }

  if (area === 'admin' && state.user.surface !== 'CPanel') {
    return <Navigate to="/app" replace />
  }

  return children
}
