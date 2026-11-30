import { Inbox, LoaderCircle, TriangleAlert } from 'lucide-react'
import type { ReactNode } from 'react'
import { describeError, toApiError } from '../../lib/api/errors'
import { Button } from '../ui/Button'

// Every data view has loading, empty and error states (SRS FR-UI-07).

export function LoadingState({ label = 'Loading…' }: { label?: string }) {
  return (
    <div
      role="status"
      className="flex items-center justify-center gap-2 py-12 text-sm text-muted-foreground"
    >
      <LoaderCircle className="size-4 animate-spin text-primary" aria-hidden="true" />
      {label}
    </div>
  )
}

export function EmptyState({
  title,
  description,
  action,
}: {
  title: string
  description?: string
  action?: ReactNode
}) {
  return (
    <div className="flex flex-col items-center justify-center gap-2 py-12 text-center">
      <span className="grid size-11 place-items-center rounded-xl border border-border bg-surface-2">
        <Inbox className="size-5 text-muted-foreground" aria-hidden="true" />
      </span>
      <p className="font-medium">{title}</p>
      {description && <p className="max-w-md text-sm text-muted-foreground">{description}</p>}
      {action}
    </div>
  )
}

/** Shows a safe message and the trace ID support needs to find the request in the logs. */
export function ErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const apiError = toApiError(error)

  return (
    <div role="alert" className="flex flex-col items-center justify-center gap-2 py-12 text-center">
      <span className="grid size-11 place-items-center rounded-xl border border-critical/30 bg-critical/12">
        <TriangleAlert className="size-5 text-critical" aria-hidden="true" />
      </span>
      <p className="font-medium">{describeError(apiError)}</p>
      {apiError.traceId && (
        <p className="font-mono text-xs text-muted-foreground">Reference: {apiError.traceId}</p>
      )}
      {onRetry && (
        <Button variant="outline" size="sm" onClick={onRetry}>
          Try again
        </Button>
      )}
    </div>
  )
}
