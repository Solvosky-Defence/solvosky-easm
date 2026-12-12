import { Ban, CircleCheck, Wifi } from 'lucide-react'
import { cn } from '../../lib/cn'

/**
 * Subdomain state as a signal icon: green signal with a tick when the subdomain resolves (Active, or New – also
 * marked "New"), dark signal with a red "no entry" badge when it stopped resolving (Inactive). The state is the
 * tooltip and is read out to screen readers.
 */
export function LiveStateIcon({ state }: { state: string }) {
  const known = state === 'Active' || state === 'New' || state === 'Inactive'
  if (!known) return <span className="text-muted-foreground">{state || '—'}</span>

  const live = state !== 'Inactive'
  const label = live ? `${state} – resolving` : 'Inactive – no longer resolving'
  return (
    <span className="inline-flex items-center gap-1.5" title={label}>
      <span className="relative inline-flex" aria-hidden="true">
        <Wifi
          className={cn('size-5', live ? 'text-emerald' : 'text-foreground')}
          strokeWidth={2.5}
        />
        {live ? (
          <CircleCheck
            className="absolute -bottom-1 -right-1.5 size-3 rounded-full bg-card text-emerald"
            strokeWidth={2.75}
          />
        ) : (
          <Ban
            className="absolute -bottom-1 -right-1.5 size-3 rounded-full bg-card text-critical"
            strokeWidth={2.75}
          />
        )}
      </span>
      {state === 'New' && (
        <span className="rounded-full border border-cyan/30 bg-cyan/10 px-1.5 py-px text-[10px] font-semibold text-cyan">
          New
        </span>
      )}
      <span className="sr-only">{label}</span>
    </span>
  )
}
