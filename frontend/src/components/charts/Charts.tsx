import { useEffect, useId, useMemo, useRef, useState } from 'react'
import type { MouseEvent } from 'react'
import { cn } from '../../lib/cn'

/*
  Module charts: dependency-free SVG (small bundle, nothing to patch, CSP friendly), animated on load and
  interactive on hover. Every chart also shows its numbers as text (legend, axis, tooltip, SVG title), so colour
  is never the only way to read it. Animations stop when the user prefers reduced motion (index.css).
*/

export interface ChartDatum {
  name: string
  value: number
}

/** Meaning-carrying values keep their status colour everywhere (red = bad, amber = needs work, green = good). */
const semanticColors: Record<string, string> = {
  // Severity and triage status
  critical: 'var(--critical)',
  high: 'var(--high)',
  medium: 'var(--medium)',
  low: 'var(--low)',
  info: 'var(--info)',
  Open: 'var(--critical)',
  Fixed: 'var(--emerald)',
  'Accept Risk': 'var(--amber)',
  'False Positive': 'var(--info)',
  // Good
  Valid: 'var(--emerald)',
  Healthy: 'var(--emerald)',
  'Up to date': 'var(--emerald)',
  'Safe (>90d)': 'var(--emerald)',
  'Spoof-protected': 'var(--emerald)',
  'TLS enforced': 'var(--emerald)',
  'BIMI ready': 'var(--emerald)',
  Enabled: 'var(--emerald)',
  Active: 'var(--emerald)',
  A: 'var(--emerald)',
  B: 'var(--low)',
  // Needs work
  Issues: 'var(--amber)',
  Outdated: 'var(--amber)',
  'Warning (<60d)': 'var(--amber)',
  'Warning (<90d)': 'var(--amber)',
  'Partial protection': 'var(--amber)',
  'Opportunistic TLS': 'var(--amber)',
  'Needs fixes': 'var(--amber)',
  'No MX record': 'var(--amber)',
  'Published (no certificate)': 'var(--amber)',
  New: 'var(--cyan)',
  C: 'var(--amber)',
  // Bad
  Invalid: 'var(--critical)',
  Vulnerable: 'var(--critical)',
  'Critical (<30d)': 'var(--critical)',
  Spoofable: 'var(--critical)',
  'Unencrypted delivery': 'var(--critical)',
  Disabled: 'var(--high)',
  D: 'var(--high)',
  F: 'var(--critical)',
  // Asset Radar: Tech Fingerprint and IP History
  'End-of-life': 'var(--critical)',
  Supported: 'var(--emerald)',
  Current: 'var(--emerald)',
  Previous: 'var(--muted-foreground)',
  Exposed: 'var(--critical)',
  'Recently moved': 'var(--high)',
  // Surface Intelligence
  Protected: 'var(--emerald)',
  Warning: 'var(--amber)',
  'Not detected / Invalid': 'var(--critical)',
  'Grade A': 'var(--emerald)',
  'Grade B': 'var(--amber)',
  'Grade C/F': 'var(--critical)',
  'Changed before': 'var(--cyan)',
  'No change': 'var(--emerald)',
  'Not exposed': 'var(--emerald)',
  'Version hidden': 'var(--muted-foreground)',
  // Neutral: nothing good or bad to report
  'Not published': 'var(--muted-foreground)',
  'Does not accept mail': 'var(--muted-foreground)',
  'Not scanned': 'var(--muted-foreground)',
  Unverified: 'var(--muted-foreground)',
  Unknown: 'var(--muted-foreground)',
  Inactive: 'var(--muted-foreground)',
}

/** Identity colours for names without a meaning (registrars, categories…), assigned in this fixed order. */
// Order checked for colour-blind separation of neighbours (light and dark themes); names stay in the legend.
const categorical = ['var(--cyan)', 'var(--high)', 'var(--violet)', 'var(--medium)', 'var(--info)']

/** Single-series colour (bars and timelines): calm cyan, so brand red keeps meaning "risk". */
const SERIES = 'var(--cyan)'

export function colorFor(name: string, index: number): string {
  return semanticColors[name] ?? categorical[index % categorical.length] ?? SERIES
}

function label(name: string): string {
  return name.length > 0 ? name.charAt(0).toUpperCase() + name.slice(1) : name
}

function percent(value: number, total: number): string {
  if (total <= 0) return '0%'
  const p = (value / total) * 100
  return p > 0 && p < 1 ? '<1%' : `${Math.round(p)}%`
}

/** Becomes true one frame after mount, so CSS transitions animate from the empty state. */
function useReveal(): boolean {
  const [shown, setShown] = useState(false)
  useEffect(() => {
    let second = 0
    const first = requestAnimationFrame(() => {
      second = requestAnimationFrame(() => setShown(true))
    })
    return () => {
      cancelAnimationFrame(first)
      cancelAnimationFrame(second)
    }
  }, [])
  return shown
}

/** An id that is safe inside SVG url(#…) references. */
function useSvgId(prefix: string): string {
  return `${prefix}-${useId().replace(/[^a-zA-Z0-9]/g, '')}`
}

function NoData() {
  return (
    <div className="grid h-44 place-items-center rounded-lg border border-dashed border-border text-xs text-muted-foreground">
      No data yet
    </div>
  )
}

/* ───────────────────────────── Donut ───────────────────────────── */

/**
 * Share of a whole (status, severity, expiry band …): animated ring, hover or focus a segment / legend row to
 * see its count and share in the centre. A slow radar ring frames it.
 */
export function DonutChart({ data, title }: { data: ChartDatum[]; title: string }) {
  const shown = useReveal()
  const [active, setActive] = useState<string | null>(null)
  const items = data.filter((d) => d.value > 0)
  const total = items.reduce((sum, d) => sum + d.value, 0)
  if (total === 0) return <NoData />

  const radius = 56
  const circumference = 2 * Math.PI * radius
  const gap = items.length > 1 ? 2.5 : 0
  const focus = items.find((d) => d.name === active) ?? null
  let offset = 0

  return (
    <div className="flex flex-wrap items-center justify-center gap-x-10 gap-y-5 py-1">
      <svg
        viewBox="0 0 160 160"
        className="size-44 shrink-0 overflow-visible"
        role="img"
        onMouseLeave={() => setActive(null)}
      >
        <title>{`${title}: ${items.map((d) => `${label(d.name)} ${d.value}`).join(', ')}`}</title>
        <circle
          className="chart-radar"
          cx="80"
          cy="80"
          r="76"
          fill="none"
          stroke="var(--border)"
          strokeWidth="1"
          strokeDasharray="1.5 5"
        />
        <circle cx="80" cy="80" r="44" fill="none" stroke="var(--border)" strokeWidth="0.75" />
        <circle cx="80" cy="80" r={radius} fill="none" stroke="var(--surface-2)" strokeWidth="14" />
        <g transform="rotate(-90 80 80)">
          {items.map((d, i) => {
            const length = (d.value / total) * circumference
            const isActive = active === d.name
            const segment = (
              <circle
                key={d.name}
                className={cn('chart-reveal cursor-pointer', isActive && 'chart-glow')}
                cx="80"
                cy="80"
                r={radius}
                fill="none"
                stroke="currentColor"
                style={{
                  color: colorFor(d.name, i),
                  transitionDelay: shown ? `${i * 90}ms` : undefined,
                  opacity: active && !isActive ? 0.35 : 1,
                }}
                strokeWidth={isActive ? 19 : 14}
                strokeDasharray={`${shown ? Math.max(0, length - gap) : 0} ${circumference}`}
                strokeDashoffset={-offset}
                onMouseEnter={() => setActive(d.name)}
              />
            )
            offset += length
            return segment
          })}
        </g>
        <text
          x="80"
          y={focus ? 74 : 77}
          textAnchor="middle"
          dominantBaseline="central"
          className="fill-foreground font-mono text-[26px] font-bold tabular-nums"
        >
          {focus ? focus.value : total}
        </text>
        <text
          x="80"
          y={focus ? 96 : 100}
          textAnchor="middle"
          className="fill-muted-foreground text-[8.5px] font-semibold uppercase tracking-[0.14em]"
        >
          {focus ? `${percent(focus.value, total)} · ${truncate(label(focus.name), 16)}` : 'Total'}
        </text>
      </svg>

      <ul className="min-w-44 max-w-64 flex-1 space-y-2 text-xs">
        {items.map((d, i) => {
          const color = colorFor(d.name, i)
          const isActive = active === d.name
          return (
            <li
              key={d.name}
              tabIndex={0}
              className={cn(
                'chart-fade-up rounded-md px-2 py-1.5 outline-none transition-colors focus-visible:ring-2 focus-visible:ring-ring',
                isActive ? 'bg-accent/60' : 'hover:bg-accent/40',
              )}
              style={{ animationDelay: `${150 + i * 70}ms` }}
              onMouseEnter={() => setActive(d.name)}
              onMouseLeave={() => setActive(null)}
              onFocus={() => setActive(d.name)}
              onBlur={() => setActive(null)}
            >
              <div className="flex items-center gap-2">
                <span
                  className="size-2.5 shrink-0 rounded-full"
                  style={{ background: color, boxShadow: `0 0 8px ${color}` }}
                  aria-hidden="true"
                />
                <span className="min-w-0 flex-1 truncate text-muted-foreground" title={d.name}>
                  {label(d.name)}
                </span>
                <span className="font-mono font-semibold tabular-nums text-foreground">
                  {d.value}
                </span>
                <span className="w-9 text-right font-mono text-[10.5px] tabular-nums text-muted-foreground">
                  {percent(d.value, total)}
                </span>
              </div>
              <span className="mt-1.5 block h-1 overflow-hidden rounded-full bg-surface-2">
                <span
                  className="chart-reveal block h-full rounded-full"
                  style={{
                    width: shown ? `${(d.value / total) * 100}%` : '0%',
                    background: color,
                    transitionDelay: `${200 + i * 70}ms`,
                  }}
                />
              </span>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

/* ───────────────────────────── Bars ───────────────────────────── */

/** Ranked horizontal bars (registrars, categories …): grow on load, hover a row to highlight it. */
export function BarChart({ data }: { data: ChartDatum[] }) {
  const shown = useReveal()
  const [active, setActive] = useState<string | null>(null)
  const max = Math.max(0, ...data.map((d) => d.value))
  const total = data.reduce((sum, d) => sum + d.value, 0)
  if (max === 0) return <NoData />

  return (
    <ul className="space-y-1.5 py-1" onMouseLeave={() => setActive(null)}>
      {data.map((d, i) => {
        const color = semanticColors[d.name] ?? SERIES
        const isActive = active === d.name
        return (
          <li
            key={d.name}
            tabIndex={0}
            className={cn(
              'chart-fade-up grid grid-cols-[minmax(0,9rem)_minmax(0,1fr)_auto] items-center gap-3 rounded-md px-2 py-1.5 text-xs outline-none transition-colors focus-visible:ring-2 focus-visible:ring-ring',
              isActive ? 'bg-accent/60' : 'hover:bg-accent/40',
              active && !isActive && 'opacity-60',
            )}
            style={{ animationDelay: `${i * 60}ms` }}
            title={`${label(d.name)}: ${d.value} (${percent(d.value, total)})`}
            onMouseEnter={() => setActive(d.name)}
            onFocus={() => setActive(d.name)}
            onBlur={() => setActive(null)}
          >
            <span className="truncate text-muted-foreground">{label(d.name)}</span>
            <span className="relative h-2 overflow-hidden rounded-full bg-surface-2">
              <span
                className={cn(
                  'chart-reveal absolute inset-y-0 left-0 rounded-full',
                  isActive && 'chart-glow',
                )}
                style={{
                  width: shown ? `${Math.max(2, (d.value / max) * 100)}%` : '0%',
                  background: `linear-gradient(90deg, color-mix(in oklab, ${color} 55%, transparent), ${color})`,
                  color,
                  transitionDelay: `${i * 70}ms`,
                }}
              />
            </span>
            <span className="flex items-baseline gap-1.5 font-mono tabular-nums">
              <span className="font-semibold text-foreground">{d.value}</span>
              <span className="w-8 text-right text-[10.5px] text-muted-foreground">
                {percent(d.value, total)}
              </span>
            </span>
          </li>
        )
      })}
    </ul>
  )
}

/* ───────────────────────────── Timeline ───────────────────────────── */

const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
const MIN_DAYS = 7

function shortDate(name: string): string {
  if (!ISO_DATE.test(name)) return name.length > 6 ? name.slice(-6) : name
  const month = MONTHS[Number(name.slice(5, 7)) - 1] ?? ''
  return `${Number(name.slice(8, 10))} ${month}`
}

/** Daily values without gaps: missing days are 0, and at least a week is shown so one day is not a lone dot. */
function continuousDays(data: ChartDatum[]): ChartDatum[] {
  if (data.length === 0 || !data.every((d) => ISO_DATE.test(d.name))) return data
  const byDay = new Map(data.map((d) => [d.name, d.value]))
  const sorted = [...data].sort((a, b) => a.name.localeCompare(b.name))
  const last = new Date(`${sorted.at(-1)!.name}T00:00:00Z`)
  const first = new Date(`${sorted[0]!.name}T00:00:00Z`)
  const minFirst = new Date(last.getTime() - (MIN_DAYS - 1) * 86_400_000)
  const start = first < minFirst ? first : minFirst
  const days: ChartDatum[] = []
  for (let t = start.getTime(); t <= last.getTime() && days.length < 120; t += 86_400_000) {
    const name = new Date(t).toISOString().slice(0, 10)
    days.push({ name, value: byDay.get(name) ?? 0 })
  }
  return days
}

/** Smooth curve through the points (Catmull-Rom as cubic Béziers), never dipping below the baseline. */
function smoothPath(points: { x: number; y: number }[], floor: number): string {
  if (points.length === 0) return ''
  const first = points[0]!
  let d = `M${first.x.toFixed(1)},${first.y.toFixed(1)}`
  for (let i = 0; i < points.length - 1; i++) {
    const p0 = points[i - 1] ?? points[i]!
    const p1 = points[i]!
    const p2 = points[i + 1]!
    const p3 = points[i + 2] ?? p2
    const c1y = Math.min(floor, p1.y + (p2.y - p0.y) / 6)
    const c2y = Math.min(floor, p2.y - (p3.y - p1.y) / 6)
    d += ` C${(p1.x + (p2.x - p0.x) / 6).toFixed(1)},${c1y.toFixed(1)} ${(p2.x - (p3.x - p1.x) / 6).toFixed(1)},${c2y.toFixed(1)} ${p2.x.toFixed(1)},${p2.y.toFixed(1)}`
  }
  return d
}

/**
 * Activity over time (e.g. results detected per day): gradient area that draws itself on load, a marker on
 * each active day, the peak labelled, and a crosshair with the exact value on hover.
 */
export function LineChart({ data, title }: { data: ChartDatum[]; title: string }) {
  const shown = useReveal()
  const gradientId = useSvgId('chart-area')
  const svgRef = useRef<SVGSVGElement>(null)
  const [hover, setHover] = useState<number | null>(null)
  const days = useMemo(() => continuousDays(data), [data])
  const max = Math.max(0, ...days.map((d) => d.value))
  if (days.length === 0 || max === 0) return <NoData />

  const width = 480
  const height = 190
  const padLeft = 30
  const padRight = 14
  const padTop = 18
  const padBottom = 26
  const plotW = width - padLeft - padRight
  const plotH = height - padTop - padBottom
  const base = padTop + plotH
  const top = max <= 4 ? max : Math.ceil(max / 2) * 2
  const step = days.length > 1 ? plotW / (days.length - 1) : 0
  const points = days.map((d, i) => ({
    ...d,
    x: days.length > 1 ? padLeft + i * step : padLeft + plotW / 2,
    y: base - (d.value / top) * plotH,
  }))
  const line = smoothPath(points, base)
  const area = `${line} L${points.at(-1)!.x.toFixed(1)},${base} L${points[0]!.x.toFixed(1)},${base} Z`
  const every = Math.max(1, Math.ceil(points.length / 7))
  const ticks = top <= 1 ? [0, top] : [0, top / 2, top]
  const peak = points.reduce((best, p) => (p.value > best.value ? p : best), points[0]!)
  const totalCount = days.reduce((sum, d) => sum + d.value, 0)
  const active = hover === null ? null : (points[hover] ?? null)
  const listed = data.length === days.length ? days : days.filter((d) => d.value > 0)

  const onMove = (event: MouseEvent<SVGRectElement>) => {
    const box = svgRef.current?.getBoundingClientRect()
    if (!box || box.width === 0) return
    const x = ((event.clientX - box.left) / box.width) * width
    const index = step > 0 ? Math.round((x - padLeft) / step) : 0
    setHover(Math.min(points.length - 1, Math.max(0, index)))
  }

  return (
    <div className="relative">
      <div className="mb-1 flex items-baseline gap-4 px-1 text-[11px] text-muted-foreground">
        <span>
          Total{' '}
          <span className="font-mono font-semibold tabular-nums text-foreground">{totalCount}</span>
        </span>
        <span>
          Peak{' '}
          <span className="font-mono font-semibold tabular-nums text-foreground">{peak.value}</span>{' '}
          on {shortDate(peak.name)}
        </span>
      </div>
      <svg
        ref={svgRef}
        viewBox={`0 0 ${width} ${height}`}
        className="h-48 w-full overflow-visible"
        role="img"
      >
        <title>{`${title}: ${listed.map((d) => `${d.name} ${d.value}`).join(', ')}`}</title>
        <defs>
          <linearGradient id={gradientId} x1="0" x2="0" y1="0" y2="1">
            <stop offset="0%" stopColor={SERIES} stopOpacity="0.35" />
            <stop offset="100%" stopColor={SERIES} stopOpacity="0" />
          </linearGradient>
        </defs>

        {ticks.map((t) => {
          const y = base - (t / top) * plotH
          return (
            <g key={t}>
              <line
                x1={padLeft}
                x2={width - padRight}
                y1={y}
                y2={y}
                stroke="var(--border)"
                strokeWidth="0.75"
              />
              <text
                x={padLeft - 8}
                y={y}
                textAnchor="end"
                dominantBaseline="central"
                className="fill-muted-foreground font-mono text-[9px]"
              >
                {Number.isInteger(t) ? t : t.toFixed(1)}
              </text>
            </g>
          )
        })}

        <path
          d={area}
          fill={`url(#${gradientId})`}
          className="chart-reveal"
          style={{ opacity: shown ? 1 : 0, transitionDelay: '350ms' }}
        />
        <path
          d={line}
          fill="none"
          stroke={SERIES}
          strokeWidth="2"
          strokeLinejoin="round"
          strokeLinecap="round"
          pathLength={1}
          strokeDasharray="1"
          strokeDashoffset={shown ? 0 : 1}
          className="chart-reveal chart-glow"
          style={{ color: SERIES }}
        />

        {points.map((p, i) =>
          p.value > 0 ? (
            <circle
              key={p.name}
              cx={p.x}
              cy={p.y}
              r={hover === i ? 5 : 3.5}
              fill="var(--background)"
              stroke={SERIES}
              strokeWidth="2"
              className="chart-reveal"
              style={{ opacity: shown ? 1 : 0, transitionDelay: `${500 + i * 25}ms` }}
            />
          ) : null,
        )}

        {/* Selective direct label: the peak only. */}
        <text
          x={peak.x}
          y={peak.y - 10}
          textAnchor="middle"
          className="chart-reveal fill-foreground font-mono text-[10px] font-semibold"
          style={{ opacity: shown && hover === null ? 1 : 0, transitionDelay: '900ms' }}
        >
          {peak.value}
        </text>

        {points.map((p, i) =>
          i % every === 0 || i === points.length - 1 ? (
            <text
              key={`x-${p.name}`}
              x={p.x}
              y={height - 6}
              textAnchor="middle"
              className={cn(
                'text-[9px]',
                hover === i ? 'fill-foreground' : 'fill-muted-foreground',
              )}
            >
              {shortDate(p.name)}
            </text>
          ) : null,
        )}

        {active && (
          <line
            x1={active.x}
            x2={active.x}
            y1={padTop}
            y2={base}
            stroke="var(--muted-foreground)"
            strokeWidth="0.75"
            opacity="0.6"
          />
        )}

        <rect
          x={padLeft - step / 2}
          y={padTop}
          width={plotW + step}
          height={plotH}
          fill="transparent"
          onMouseMove={onMove}
          onMouseLeave={() => setHover(null)}
        />
      </svg>

      {active && (
        <div
          className="pointer-events-none absolute top-6 z-10 -translate-x-1/2 whitespace-nowrap rounded-md border border-border bg-popover px-2.5 py-1.5 text-[11px] shadow-lg"
          style={{ left: `${(active.x / width) * 100}%` }}
          role="status"
        >
          <div className="text-muted-foreground">{shortDate(active.name)}</div>
          <div className="font-mono font-semibold tabular-nums text-foreground">
            {active.value} {active.value === 1 ? 'result' : 'results'}
          </div>
        </div>
      )}
    </div>
  )
}

function truncate(text: string, max: number): string {
  return text.length > max ? `${text.slice(0, max - 1)}…` : text
}
