import { ShieldCheck } from 'lucide-react'
import { Link } from 'react-router'
import type { ModulePosture, TopRisk } from './overview-api'
import { SEVERITIES, timeAgo } from './severity'

/** The most serious open findings, each linking to its module page. */
export function TopRisks({ risks, modules }: { risks: TopRisk[]; modules: ModulePosture[] }) {
  if (risks.length === 0) {
    return (
      <div className="flex h-full flex-col items-center justify-center gap-2 py-8 text-center">
        <ShieldCheck className="size-8 text-emerald" aria-hidden="true" />
        <p className="text-sm font-semibold">Nothing urgent</p>
        <p className="text-xs text-muted-foreground">There are no open findings right now.</p>
      </div>
    )
  }

  return (
    <ul className="divide-y divide-border/70">
      {risks.map((risk) => {
        const severity = SEVERITIES.find((s) => s.label === risk.severity) ?? SEVERITIES[3]!
        const module = modules.find((m) => m.code === risk.moduleCode)
        return (
          <li key={risk.id}>
            <Link
              to={`/app/m/${module?.routeKey ?? risk.moduleCode}/${risk.subModuleCode}`}
              className="flex items-start gap-3 rounded-lg px-1 py-2.5 transition duration-150 hover:translate-x-0.5 hover:bg-accent/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
            >
              <span
                className="mt-0.5 shrink-0 rounded px-1.5 py-0.5 text-[10px] font-bold text-white"
                style={{ backgroundColor: severity.color }}
              >
                {severity.label}
              </span>
              <span className="min-w-0 flex-1">
                <span className="block truncate text-[13px] font-medium" title={risk.title}>
                  {risk.title}
                </span>
                <span className="block truncate text-[11px] text-muted-foreground">
                  {module?.name ?? risk.moduleCode} · {risk.reference} · found{' '}
                  {timeAgo(risk.firstSeenAt)}
                </span>
              </span>
            </Link>
          </li>
        )
      })}
    </ul>
  )
}
