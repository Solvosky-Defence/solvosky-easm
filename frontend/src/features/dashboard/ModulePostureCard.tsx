import { ArrowUpRight } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { Badge } from '../../components/ui/Badge'
import { accentClasses, moduleAccent, moduleIcon } from '../../config/module-icons'
import { cn } from '../../lib/cn'
import { CountUp } from './CountUp'
import type { ModulePosture } from './overview-api'
import { RiskMeter } from './RiskMeter'
import { SEVERITIES, gradeColor, timeAgo } from './severity'

/**
 * One module on the overview: its rating on a meter (the needle swings from 0 to the score again on hover), the
 * grade, the four severity counts and its last scan.
 */
export function ModulePostureCard({ module }: { module: ModulePosture }) {
  const [replay, setReplay] = useState(0)
  const Icon = moduleIcon(module.iconKey)
  const colors = accentClasses[moduleAccent(module.iconKey)]
  const soon = module.status === 'ComingSoon'
  const to = module.firstPage
    ? `/app/m/${module.routeKey}/${module.firstPage}`
    : `/app/m/${module.routeKey}`
  const grade = module.rating ? gradeColor(module.rating.grade) : undefined
  const again = () => setReplay((r) => r + 1)

  return (
    <Link
      to={to}
      onMouseEnter={again}
      onFocus={again}
      className="panel group relative flex flex-col gap-3 overflow-hidden p-4 transition duration-200 hover:-translate-y-1 hover:border-primary/40 hover:shadow-xl focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
    >
      {grade && (
        <span
          className="pointer-events-none absolute -right-10 -top-10 size-28 rounded-full opacity-0 blur-3xl transition-opacity duration-300 group-hover:opacity-25"
          style={{ backgroundColor: grade }}
          aria-hidden="true"
        />
      )}
      <div className="flex items-center gap-3">
        <span
          className={cn(
            'grid size-9 shrink-0 place-items-center rounded-lg border border-border transition-transform duration-200 group-hover:scale-110',
            colors.soft,
          )}
        >
          <Icon className={cn('size-4', colors.text)} aria-hidden="true" />
        </span>
        <span className="min-w-0 flex-1">
          <span className="block truncate font-display font-semibold">{module.name}</span>
          <span className="block text-[11px] text-muted-foreground">
            {soon
              ? 'Coming soon'
              : module.rating
                ? `Last scan ${timeAgo(module.lastScanAt)}`
                : 'Not scanned yet'}
          </span>
        </span>
        {soon ? (
          <Badge>Soon</Badge>
        ) : module.rating ? (
          <span
            className="grid size-8 place-items-center rounded-md font-display text-sm font-bold text-white shadow-sm"
            style={{ backgroundColor: grade }}
            title={`Grade ${module.rating.grade} · ${module.rating.score}/100 (${module.rating.label})`}
          >
            {module.rating.grade}
          </span>
        ) : (
          <ArrowUpRight
            className="size-4 text-muted-foreground group-hover:text-foreground"
            aria-hidden="true"
          />
        )}
      </div>

      {soon ? (
        module.description && (
          <p className="line-clamp-2 text-[12.5px] text-muted-foreground">{module.description}</p>
        )
      ) : (
        <>
          <div className="flex items-center gap-4">
            <RiskMeter
              score={module.rating?.score}
              replay={replay}
              className="w-[150px] shrink-0"
            />
            <div className="min-w-0 space-y-1">
              <p className="text-[12px] font-semibold">
                {module.rating
                  ? `${module.rating.label} · ${module.rating.score}/100`
                  : 'Not rated yet'}
              </p>
              {module.description && (
                <p className="line-clamp-3 text-[11.5px] text-muted-foreground">
                  {module.description}
                </p>
              )}
            </div>
          </div>
          <dl className="grid grid-cols-4 gap-1 border-t border-border pt-2 text-center">
            {SEVERITIES.map((s) => (
              <div
                key={s.key}
                className="rounded-md py-0.5 transition-colors group-hover:bg-surface-2/60"
              >
                <dt className={cn('text-[10px] font-semibold', s.text)}>{s.label}</dt>
                <dd className="font-mono text-sm font-semibold tabular-nums">
                  <CountUp value={module.open[s.key]} />
                </dd>
              </div>
            ))}
          </dl>
        </>
      )}
    </Link>
  )
}
