import { ChevronRight } from 'lucide-react'
import type { SpiderNode } from './api'

/**
 * Where you are in the web: the organisation, then every opened node. Clicking a step closes everything below it.
 */
export function SpiderTrail({
  organization,
  chain,
  onJump,
}: {
  organization: string
  chain: SpiderNode[]
  onJump: (depth: number) => void
}) {
  const steps = [organization, ...chain.map((n) => n.label)]

  return (
    <nav aria-label="Opened path" className="min-w-0">
      <ol className="flex flex-wrap items-center gap-1 text-[12.5px]">
        {steps.map((label, depth) => {
          const last = depth === steps.length - 1
          return (
            <li key={`${depth}-${label}`} className="flex min-w-0 items-center gap-1">
              {depth > 0 && (
                <ChevronRight
                  className="size-3.5 shrink-0 text-muted-foreground"
                  aria-hidden="true"
                />
              )}
              {last ? (
                <span
                  aria-current="location"
                  className="truncate font-mono font-semibold text-foreground"
                >
                  {label}
                </span>
              ) : (
                <button
                  type="button"
                  onClick={() => onJump(depth)}
                  className="truncate rounded px-1 font-mono text-muted-foreground transition-colors hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                >
                  {label}
                </button>
              )}
            </li>
          )
        })}
      </ol>
    </nav>
  )
}
