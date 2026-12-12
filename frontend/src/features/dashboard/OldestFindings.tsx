import { Link } from 'react-router'
import type { OldFinding } from './insights-api'
import { pageLink } from './insights-api'
import { SEVERITIES } from './severity'

/** The serious findings that have waited longest, each linking to its page. */
export function OldestFindings({ findings }: { findings: OldFinding[] }) {
  if (findings.length === 0) return null
  return (
    <div className="border-t border-border pt-3">
      <p className="mb-2 text-[11px] font-semibold text-muted-foreground">
        Oldest serious findings
      </p>
      <ul className="space-y-1">
        {findings.map((f) => {
          const severity = SEVERITIES.find((s) => s.label === f.severity) ?? SEVERITIES[1]!
          return (
            <li key={f.findingId}>
              <Link
                to={pageLink(f.moduleCode, f.subModuleCode)}
                className="group flex items-center gap-2 rounded-md px-1 py-1 text-[12px] transition-colors hover:bg-accent/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
              >
                <span
                  className="h-4 w-1 shrink-0 rounded-sm transition-transform group-hover:scale-y-125"
                  style={{ backgroundColor: severity.color }}
                  aria-hidden="true"
                />
                <span className="min-w-0 flex-1 truncate" title={f.title}>
                  {f.title}
                </span>
                <span
                  className="shrink-0 font-mono text-[11px] font-semibold"
                  style={{ color: severity.color }}
                >
                  {f.daysOpen}d
                </span>
              </Link>
            </li>
          )
        })}
      </ul>
    </div>
  )
}
