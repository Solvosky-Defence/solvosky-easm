import { isRouteErrorResponse, Link, useRouteError } from 'react-router'
import { ErrorState } from '../components/feedback/States'
import { LogoMark } from '../components/ui/Logo'

export function NotFoundPage() {
  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-3 bg-background text-center">
      <LogoMark className="h-12" />
      <p className="font-display text-6xl font-bold text-muted-foreground/50">404</p>
      <p className="font-medium">Page not found</p>
      <Link to="/app" className="text-sm text-primary hover:underline">
        Go to the workspace
      </Link>
    </div>
  )
}

/** Catches errors thrown while loading or rendering a route. Shows no stack traces. */
export function RouteErrorPage() {
  const error = useRouteError()

  if (isRouteErrorResponse(error) && error.status === 404) {
    return <NotFoundPage />
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-background">
      <ErrorState error={error} onRetry={() => window.location.reload()} />
    </div>
  )
}
