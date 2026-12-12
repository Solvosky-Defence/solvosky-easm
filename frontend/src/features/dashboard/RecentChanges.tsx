import { CircleCheck, Plus, Radar } from 'lucide-react'
import { Link } from 'react-router'
import { BigStat } from './BigStat'
import { ChangesChart, FIXED_COLOR, FOUND_COLOR } from './ChangesChart'
import { daysFromChanges } from './insight-charts'
import type { ChangeDay, SurfaceChange } from './insights-api'
import { pageLink } from './insights-api'
import { SEVERITIES, timeAgo } from './severity'

const LATEST = 4

/**
 * What changed in the attack surface in the last 7 days: found and fixed as two trend lines, the week's totals, and
 * the latest changes, each linking to its page.
 */
export function RecentChanges({ days, changes }: { days: ChangeDay[]; changes: SurfaceChange[] }) {
  // An older API sends no per-day numbers: build them from the latest changes instead.
  const series = days.length > 0 ? days : daysFromChanges(changes)
  const foundOn = (d: ChangeDay) => d.found.critical + d.found.high + d.found.medium + d.found.low
  const found = series.reduce((s, d) => s + foundOn(d), 0)
  const fixed = series.reduce((s, d) => s + d.fixed, 0)
  const today = series[series.length - 1]

  if (found + fixed === 0 && changes.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center gap-2 py-8 text-center">
        <Radar className="size-8 text-muted-foreground" aria-hidden="true" />
        <p className="text-sm font-semibold">No changes this week</p>
        <p className="text-xs text-muted-foreground">
          Nothing new was found or fixed in the last 7 days.
        </p>
      </div>
    )
  }

  return (
    <div className="space-y-4">
      <ChangesChart days={series} />

      <dl className="grid grid-cols-2 gap-4 border-t border-border pt-4">
        <BigStat
          value={found}
          label="Found this week"
          hint={`${today ? foundOn(today) : 0} today`}
          color={FOUND_COLOR}
        />
        <BigStat
          value={fixed}
          label="Fixed this week"
          hint={`${today?.fixed ?? 0} today`}
          color={FIXED_COLOR}
        />
      </dl>

      {changes.length > 0 && (
        <ul className="grid gap-1 border-t border-border pt-2 sm:grid-cols-2">
          {changes.slice(0, LATEST).map((c) => {
            const severity = SEVERITIES.find((s) => s.label === c.severity) ?? SEVERITIES[3]!
            const color = c.fixed ? FIXED_COLOR : severity.color
            const Icon = c.fixed ? CircleCheck : Plus
            return (
              <li key={`${c.findingId}-${c.fixed ? 'fixed' : 'found'}`}>
                <Link
                  to={pageLink(c.moduleCode, c.subModuleCode)}
                  className="group flex items-center gap-2 rounded-lg px-1.5 py-1.5 transition-colors hover:bg-accent/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
                >
                  <span
                    className="grid size-7 shrink-0 place-items-center rounded-full transition-transform group-hover:scale-110"
                    style={{
                      backgroundColor: `color-mix(in oklab, ${color} 16%, transparent)`,
                      color,
                    }}
                  >
                    <Icon className="size-3.5" aria-hidden="true" />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-[12px] font-medium" title={c.title}>
                      {c.title}
                    </span>
                    <span className="block truncate text-[10.5px] text-muted-foreground">
                      <span className="font-semibold" style={{ color }}>
                        {c.fixed ? 'Fixed' : `New · ${c.severity}`}
                      </span>{' '}
                      · {c.subModuleName} · {timeAgo(c.at)}
                    </span>
                  </span>
                </Link>
              </li>
            )
          })}
        </ul>
      )}
    </div>
  )
}
