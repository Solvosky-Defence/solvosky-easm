import { useId, useRef, useState } from 'react'
import type { MouseEvent } from 'react'
import { cn } from '../../lib/cn'
import type { TrendPoint } from './overview-api'
import { SEVERITIES } from './severity'
import {
  dayAt,
  labelledDays,
  niceMax,
  openTotal,
  scales,
  seriesPaths,
  seriousTotal,
} from './trend-chart'
import type { ChartBox } from './trend-chart'
import { useReveal } from './use-reveal'

const BOX: ChartBox = { width: 760, height: 240, left: 40, right: 14, top: 14, bottom: 28 }

function dayLabel(day: string): string {
  return new Date(`${day}T00:00:00Z`).toLocaleDateString('en-IN', {
    day: 'numeric',
    month: 'short',
    timeZone: 'UTC',
  })
}

/**
 * Open findings over the last 30 days: a smooth glowing line with a fading area for all open findings, and a thin
 * line for the Critical and High ones. Hovering shows the day's numbers by severity and what was found and fixed.
 * The chart draws itself in from the left.
 */
export function ActivityTrend({ trend }: { trend: TrendPoint[] }) {
  const id = useId().replace(/[^a-zA-Z0-9]/g, '')
  const svg = useRef<SVGSVGElement>(null)
  const shown = useReveal()
  const [hover, setHover] = useState<number | null>(null)

  const found = trend.reduce((sum, t) => sum + t.opened, 0)
  const fixed = trend.reduce((sum, t) => sum + t.resolved, 0)
  const last = trend.at(-1)
  const openNow = last ? openTotal(last) : 0
  const totals = trend.map(openTotal)
  const serious = trend.map(seriousTotal)
  const max = niceMax(Math.max(0, ...totals))
  const all = seriesPaths(totals, BOX, max)
  const top = seriesPaths(serious, BOX, max)
  const { x, y, plotWidth, plotHeight } = scales(BOX, trend.length, max)
  const point = hover !== null ? trend[hover] : undefined

  const onMove = (e: MouseEvent<SVGSVGElement>) => {
    const rect = svg.current?.getBoundingClientRect()
    if (!rect || rect.width === 0 || !Number.isFinite(e.clientX)) return
    setHover(dayAt(((e.clientX - rect.left) / rect.width) * BOX.width, BOX, trend.length))
  }

  return (
    <div className="flex h-full flex-col gap-3">
      <dl className="grid grid-cols-3 gap-3">
        <Total label="Open now" value={openNow} className="text-foreground" />
        <Total label="Found in 30 days" value={found} className="text-high" />
        <Total label="Fixed in 30 days" value={fixed} className="text-emerald" />
      </dl>

      {openNow + found + fixed === 0 ? (
        <div className="grid flex-1 place-items-center rounded-lg border border-dashed border-border py-10 text-xs text-muted-foreground">
          No findings in the last 30 days
        </div>
      ) : (
        <div className="relative rounded-lg bg-surface-2/40 p-2">
          <svg
            ref={svg}
            viewBox={`0 0 ${BOX.width} ${BOX.height}`}
            className="w-full select-none"
            role="img"
            aria-label={`Open findings over the last 30 days: ${openNow} open now, ${found} found, ${fixed} fixed`}
            onMouseMove={onMove}
            onMouseLeave={() => setHover(null)}
          >
            <defs>
              <linearGradient id={`${id}-stroke`} x1="0" x2="1" y1="0" y2="0">
                <stop offset="0%" stopColor="var(--sev-medium)" />
                <stop offset="55%" stopColor="var(--sev-high)" />
                <stop offset="100%" stopColor="var(--sev-critical)" />
              </linearGradient>
              <linearGradient id={`${id}-fill`} x1="0" x2="0" y1="0" y2="1">
                <stop offset="0%" stopColor="var(--sev-high)" stopOpacity="0.45" />
                <stop offset="100%" stopColor="var(--sev-high)" stopOpacity="0" />
              </linearGradient>
              <filter id={`${id}-glow`} x="-5%" y="-20%" width="110%" height="140%">
                <feGaussianBlur stdDeviation="3" result="blur" />
                <feMerge>
                  <feMergeNode in="blur" />
                  <feMergeNode in="SourceGraphic" />
                </feMerge>
              </filter>
              <clipPath id={`${id}-reveal`}>
                <rect
                  x={BOX.left}
                  y="0"
                  width={plotWidth}
                  height={BOX.height}
                  style={{
                    transform: shown ? 'scaleX(1)' : 'scaleX(0)',
                    transformOrigin: `${BOX.left}px 0`,
                    transition: 'transform 1300ms cubic-bezier(0.22, 1, 0.36, 1)',
                  }}
                />
              </clipPath>
            </defs>

            {[0, 0.25, 0.5, 0.75, 1].map((f) => (
              <g key={f}>
                <line
                  x1={BOX.left}
                  x2={BOX.width - BOX.right}
                  y1={y(max * f)}
                  y2={y(max * f)}
                  stroke="var(--border)"
                  strokeDasharray={f === 0 ? undefined : '2 6'}
                />
                <text
                  x={BOX.left - 8}
                  y={y(max * f) + 3}
                  textAnchor="end"
                  className="fill-muted-foreground text-[10px] tabular-nums"
                >
                  {Math.round(max * f)}
                </text>
              </g>
            ))}
            {labelledDays(trend.length).map((i) => (
              <g key={i}>
                <line
                  x1={x(i)}
                  x2={x(i)}
                  y1={BOX.top}
                  y2={BOX.top + plotHeight}
                  stroke="var(--border)"
                  strokeDasharray="2 6"
                />
                <text
                  x={x(i)}
                  y={BOX.height - 8}
                  textAnchor="middle"
                  className="fill-muted-foreground text-[10px]"
                >
                  {dayLabel(trend[i]!.day)}
                </text>
              </g>
            ))}

            <g clipPath={`url(#${id}-reveal)`}>
              <path d={all.area} fill={`url(#${id}-fill)`} />
              <path
                d={all.line}
                fill="none"
                stroke={`url(#${id}-stroke)`}
                strokeWidth="2.5"
                strokeLinecap="round"
                filter={`url(#${id}-glow)`}
              />
              <path
                d={top.line}
                fill="none"
                stroke="var(--sev-critical)"
                strokeWidth="1.5"
                strokeDasharray="5 4"
                strokeOpacity="0.85"
              />
            </g>

            {point && hover !== null && (
              <g pointerEvents="none">
                <line
                  x1={x(hover)}
                  x2={x(hover)}
                  y1={BOX.top}
                  y2={BOX.top + plotHeight}
                  stroke="var(--foreground)"
                  strokeOpacity="0.35"
                />
                <circle
                  cx={x(hover)}
                  cy={y(openTotal(point))}
                  r="5"
                  fill="var(--sev-high)"
                  stroke="var(--card)"
                  strokeWidth="2"
                />
                <circle
                  cx={x(hover)}
                  cy={y(seriousTotal(point))}
                  r="3.5"
                  fill="var(--sev-critical)"
                  stroke="var(--card)"
                  strokeWidth="1.5"
                />
              </g>
            )}
          </svg>

          {point && hover !== null && (
            <div
              role="status"
              className="pointer-events-none absolute top-2 z-10 w-48 rounded-lg border border-border bg-popover px-3 py-2 text-[11.5px] shadow-xl"
              style={{
                left: `${(x(hover) / BOX.width) * 100}%`,
                transform:
                  hover > trend.length / 2 ? 'translateX(calc(-100% - 14px))' : 'translateX(14px)',
              }}
            >
              <p className="mb-1 flex justify-between font-semibold">
                <span>{dayLabel(point.day)}</span>
                <span className="tabular-nums">{openTotal(point)} open</span>
              </p>
              {SEVERITIES.map((s) => (
                <p key={s.key} className="flex items-center justify-between gap-2">
                  <span className="inline-flex items-center gap-1.5 text-muted-foreground">
                    <span
                      className="size-2 rounded-sm"
                      style={{ backgroundColor: s.color }}
                      aria-hidden="true"
                    />
                    {s.label}
                  </span>
                  <span className="font-semibold tabular-nums">{point.open[s.key]}</span>
                </p>
              ))}
              <p className="mt-1 border-t border-border pt-1 text-muted-foreground">
                Found <span className="font-semibold text-foreground">{point.opened}</span> · Fixed{' '}
                <span className="font-semibold text-foreground">{point.resolved}</span>
              </p>
            </div>
          )}

          <ul className="mt-1 flex flex-wrap gap-x-4 gap-y-1 px-1 text-[11px] text-muted-foreground">
            <li className="inline-flex items-center gap-1.5">
              <span
                className="h-0.5 w-4 rounded-full"
                style={{
                  background: 'linear-gradient(90deg, var(--sev-medium), var(--sev-critical))',
                }}
                aria-hidden="true"
              />
              All open findings
            </li>
            <li className="inline-flex items-center gap-1.5">
              <span
                className="h-0 w-4 border-t-2 border-dashed border-critical"
                aria-hidden="true"
              />
              Critical &amp; high
            </li>
          </ul>
        </div>
      )}
    </div>
  )
}

function Total({ label, value, className }: { label: string; value: number; className?: string }) {
  return (
    <div className="rounded-lg border border-border bg-surface-2/60 px-3 py-2 transition duration-200 hover:-translate-y-0.5 hover:border-primary/30 hover:shadow-md">
      <dt className="text-[11px] text-muted-foreground">{label}</dt>
      <dd className={cn('font-mono text-xl font-semibold tabular-nums', className)}>
        {value.toLocaleString('en-IN')}
      </dd>
    </div>
  )
}
