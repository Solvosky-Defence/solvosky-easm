import { Activity, CheckCheck, Clock3, Server } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { CountUp } from './CountUp'
import type { Overview } from './overview-api'
import { SEVERITIES, shares, timeAgo } from './severity'
import { SeverityBar } from './SeverityBar'

/** Open findings by severity (tiles and one proportion bar) and the key numbers under them. */
export function SeverityOverview({ overview }: { overview: Overview }) {
  const { open } = overview
  const share = shares(open)

  return (
    <div className="flex h-full flex-col gap-4">
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {SEVERITIES.map((s) => (
          <div
            key={s.key}
            className="group relative overflow-hidden rounded-lg border border-border bg-surface-2 p-3 transition duration-200 hover:-translate-y-0.5 hover:shadow-lg"
          >
            <span
              className="absolute inset-y-0 left-0 w-1 transition-[width] duration-200 group-hover:w-1.5"
              style={{ backgroundColor: s.color }}
              aria-hidden="true"
            />
            <span
              className="pointer-events-none absolute -right-6 -top-6 size-20 rounded-full opacity-0 blur-2xl transition-opacity duration-300 group-hover:opacity-30"
              style={{ backgroundColor: s.color }}
              aria-hidden="true"
            />
            <p className={`text-[11px] font-semibold ${s.text}`}>{s.label}</p>
            <CountUp
              value={open[s.key]}
              className="mt-1 block font-mono text-3xl font-semibold tabular-nums"
            />
            <p className="text-[11px] text-muted-foreground">{Math.round(share[s.key])}% of open</p>
          </div>
        ))}
      </div>

      <div>
        <div className="mb-1.5 flex items-baseline justify-between text-xs">
          <span className="font-semibold">
            <CountUp value={open.total} /> open findings
          </span>
          <span className="text-muted-foreground">by severity</span>
        </div>
        <SeverityBar counts={open} className="h-2.5" />
      </div>

      <dl className="mt-auto grid grid-cols-2 gap-3 border-t border-border pt-4 lg:grid-cols-4">
        <Stat icon={Server} label="Monitored assets" value={<CountUp value={overview.assets} />} />
        <Stat
          icon={Activity}
          label="New this week"
          value={<CountUp value={overview.newLast7Days} />}
        />
        <Stat
          icon={CheckCheck}
          label="Fixed in 30 days"
          value={<CountUp value={overview.resolvedLast30Days} />}
        />
        <Stat icon={Clock3} label="Last scan" value={timeAgo(overview.lastScanAt)} />
      </dl>
    </div>
  )
}

function Stat({ icon: Icon, label, value }: { icon: LucideIcon; label: string; value: ReactNode }) {
  return (
    <div className="group flex items-center gap-2.5 rounded-lg p-1 transition-colors hover:bg-surface-2/70">
      <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-surface-2 text-muted-foreground transition-colors group-hover:text-primary">
        <Icon className="size-4" aria-hidden="true" />
      </span>
      <div className="min-w-0">
        <dt className="text-[11px] text-muted-foreground">{label}</dt>
        <dd className="truncate text-sm font-semibold tabular-nums">{value}</dd>
      </div>
    </div>
  )
}
