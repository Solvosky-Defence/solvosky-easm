import { ExternalLink } from 'lucide-react'
import { Link } from 'react-router'
import { moduleIcon } from '../../../../config/module-icons'
import { cn } from '../../../../lib/cn'
import { AlertChips } from '../../AlertChips'
import type { ModuleFindings } from '../api'

/**
 * Findings of the asset per module: open (with their severities) and resolved, and a link to the module's page.
 * Clicking a module shows only its findings in the list below; clicking it again shows all.
 */
export function ModuleFindingsTable({
  modules,
  selected,
  onSelect,
}: {
  /** Undefined while loading. */
  modules: ModuleFindings[] | undefined
  selected: string | undefined
  onSelect: (code: string | undefined) => void
}) {
  return (
    <section className="panel overflow-hidden" aria-label="Findings by module">
      <div className="grid grid-cols-[minmax(0,1fr)_90px_90px_56px] items-center gap-3 border-b border-border px-4 py-3 text-[12.5px] font-semibold">
        <span>Findings</span>
        <span className="text-center">Open</span>
        <span className="text-center">Resolved</span>
        <span className="text-center">View</span>
      </div>
      {modules === undefined ? (
        <div role="status" className="space-y-2 p-4">
          <span className="sr-only">Loading findings by module…</span>
          {[0, 1, 2].map((i) => (
            <div key={i} className="h-8 animate-pulse rounded-md bg-surface-2" />
          ))}
        </div>
      ) : modules.length === 0 ? (
        <p className="px-4 py-6 text-center text-[13px] text-muted-foreground">
          No findings on this asset yet.
        </p>
      ) : (
        <ul>
          {modules.map((m) => {
            const Icon = moduleIcon(m.iconKey ?? '')
            const active = selected === m.code
            return (
              <li
                key={m.code}
                className={cn(
                  'grid grid-cols-[minmax(0,1fr)_90px_90px_56px] items-center gap-3 border-b border-border px-4 py-2.5 last:border-b-0',
                  active && 'bg-accent/60',
                )}
              >
                <button
                  type="button"
                  aria-pressed={active}
                  onClick={() => onSelect(active ? undefined : m.code)}
                  className="flex min-w-0 items-center gap-2.5 rounded-md text-left text-[13px] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                >
                  <Icon className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
                  <span className="truncate font-medium">{m.name}</span>
                  {m.open.total > 0 && (
                    <span className="hidden xl:inline-flex">
                      <AlertChips counts={m.open} />
                    </span>
                  )}
                </button>
                <span
                  className={cn(
                    'text-center font-semibold tabular-nums',
                    m.open.total > 0 ? 'text-critical' : 'text-muted-foreground',
                  )}
                >
                  {m.open.total.toLocaleString('en-IN')}
                </span>
                <span
                  className={cn(
                    'text-center font-semibold tabular-nums',
                    m.resolved > 0 ? 'text-emerald' : 'text-muted-foreground',
                  )}
                >
                  {m.resolved.toLocaleString('en-IN')}
                </span>
                <span className="flex justify-center">
                  {m.routeKey ? (
                    <Link
                      to={`/app/m/${m.routeKey}`}
                      aria-label={`Open ${m.name}`}
                      className="grid size-7 place-items-center rounded-md text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                    >
                      <ExternalLink className="size-4" aria-hidden="true" />
                    </Link>
                  ) : (
                    <span className="text-muted-foreground">—</span>
                  )}
                </span>
              </li>
            )
          })}
        </ul>
      )}
    </section>
  )
}
