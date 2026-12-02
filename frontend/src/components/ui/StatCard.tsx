import type { ReactNode } from 'react'
import { accentClasses } from '../../config/module-icons'
import type { Accent } from '../../config/module-icons'
import { cn } from '../../lib/cn'
import { Skeleton } from './Skeleton'

/**
 * Summary number card (module pages, dashboard). Pass `value={undefined}` while no data exists –
 * it shows a dash instead of a made-up number. `loading` shows a placeholder while the number is fetched.
 */
export function StatCard({
  label,
  value,
  description,
  accent = 'primary',
  icon,
  loading = false,
}: {
  label: string
  value: number | string | undefined
  description?: ReactNode
  accent?: Accent
  icon?: ReactNode
  loading?: boolean
}) {
  const colors = accentClasses[accent]
  const shown =
    value === undefined ? '—' : typeof value === 'number' ? value.toLocaleString('en-IN') : value

  return (
    <div className="panel flex flex-col gap-1 p-4">
      <div className="flex items-center justify-between gap-2">
        <p className={cn('text-[10px] font-semibold uppercase tracking-[0.14em]', colors.text)}>
          {label}
        </p>
        {icon && <span className={cn('shrink-0', colors.text)}>{icon}</span>}
      </div>
      {loading ? (
        <span role="status" className="flex h-9 items-center">
          <span className="sr-only">Loading {label}…</span>
          <Skeleton className="h-7 w-20" />
        </span>
      ) : (
        <p className="font-display text-3xl font-bold tabular-nums">{shown}</p>
      )}
      {description && <p className="text-xs text-muted-foreground">{description}</p>}
    </div>
  )
}
