import { ChevronRight, Clock } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { Fragment } from 'react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { accentClasses } from '../config/module-icons'
import type { Accent } from '../config/module-icons'
import { cn } from '../lib/cn'

export interface Crumb {
  label: string
  to?: string
}

export function PageHeader({
  title,
  description,
  actions,
  breadcrumbs,
  icon: Icon,
  accent = 'primary',
  badge,
}: {
  title: string
  description?: ReactNode
  actions?: ReactNode
  breadcrumbs?: Crumb[]
  icon?: LucideIcon
  accent?: Accent
  badge?: ReactNode
}) {
  const colors = accentClasses[accent]

  return (
    <div className="mb-5">
      {breadcrumbs && breadcrumbs.length > 0 && (
        <nav aria-label="Breadcrumb" className="mb-3">
          <ol className="flex flex-wrap items-center gap-1 text-xs text-muted-foreground">
            {breadcrumbs.map((crumb, index) => (
              <Fragment key={`${crumb.label}-${index}`}>
                <li className="flex items-center gap-1">
                  {index > 0 && <ChevronRight className="size-3" aria-hidden="true" />}
                  {crumb.to ? (
                    <Link to={crumb.to} className="hover:text-foreground">
                      {crumb.label}
                    </Link>
                  ) : (
                    <span
                      className="font-medium text-foreground"
                      aria-current={index === breadcrumbs.length - 1 ? 'page' : undefined}
                    >
                      {crumb.label}
                    </span>
                  )}
                </li>
              </Fragment>
            ))}
          </ol>
        </nav>
      )}

      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex min-w-0 items-start gap-3">
          {Icon && (
            <span
              className={cn(
                'grid size-11 shrink-0 place-items-center rounded-xl border border-border',
                colors.soft,
              )}
            >
              <Icon className={cn('size-5', colors.text)} aria-hidden="true" />
            </span>
          )}
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="font-display text-2xl font-bold tracking-tight">{title}</h1>
              {badge}
            </div>
            {description && <p className="mt-1 text-sm text-muted-foreground">{description}</p>}
          </div>
        </div>
        {actions && <div className="flex items-center gap-2">{actions}</div>}
      </div>
    </div>
  )
}

/** Placeholder card for pages whose data arrives in a later phase. */
export function PlannedPanel({ phase, children }: { phase: string; children: ReactNode }) {
  return (
    <div className="panel flex items-start gap-3 border-dashed p-6 text-sm text-muted-foreground">
      <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-primary/12 text-primary">
        <Clock className="size-4" aria-hidden="true" />
      </span>
      <div>
        <p className="mb-1 font-medium text-foreground">Planned for {phase}</p>
        {children}
      </div>
    </div>
  )
}
