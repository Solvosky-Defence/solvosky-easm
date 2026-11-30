/*
  Small dependency-free SVG/CSS charts (no chart library = smaller bundle, nothing to patch, CSP friendly).
  Every chart also shows its numbers as text, so colour is never the only way to read it.
*/

export interface ChartDatum {
  name: string
  value: number
}

const severityColors: Record<string, string> = {
  critical: 'var(--critical)',
  high: 'var(--high)',
  medium: 'var(--medium)',
  low: 'var(--low)',
  info: 'var(--info)',
}

const statusColors: Record<string, string> = {
  Open: 'var(--critical)',
  Fixed: 'var(--emerald)',
  'Accept Risk': 'var(--amber)',
  'False Positive': 'var(--info)',
}

const namedColors: Record<string, string> = {
  Valid: 'var(--emerald)',
  'Up to date': 'var(--emerald)',
  'Safe (>90d)': 'var(--emerald)',
  Issues: 'var(--amber)',
  Outdated: 'var(--amber)',
  'Warning (<90d)': 'var(--amber)',
  Invalid: 'var(--critical)',
  Vulnerable: 'var(--critical)',
  'Critical (<30d)': 'var(--critical)',
  A: 'var(--emerald)',
  B: 'var(--low)',
  C: 'var(--amber)',
  F: 'var(--critical)',
}

const palette = [
  'var(--primary)',
  'var(--cyan)',
  'var(--violet)',
  'var(--amber)',
  'var(--emerald)',
  'var(--high)',
  'var(--low)',
]

export function colorFor(name: string, index: number): string {
  return (
    severityColors[name] ??
    statusColors[name] ??
    namedColors[name] ??
    palette[index % palette.length] ??
    'var(--primary)'
  )
}

function label(name: string): string {
  return name.length > 0 ? name.charAt(0).toUpperCase() + name.slice(1) : name
}

function NoData() {
  return (
    <div className="grid h-44 place-items-center text-xs text-muted-foreground">No data yet</div>
  )
}

export function DonutChart({ data, title }: { data: ChartDatum[]; title: string }) {
  const total = data.reduce((sum, d) => sum + d.value, 0)
  if (total === 0) return <NoData />

  const radius = 52
  const circumference = 2 * Math.PI * radius
  let offset = 0

  return (
    <div className="flex flex-wrap items-center justify-center gap-6">
      <svg viewBox="0 0 140 140" className="size-40 shrink-0 -rotate-90" role="img">
        <title>{`${title}: ${data.map((d) => `${label(d.name)} ${d.value}`).join(', ')}`}</title>
        <circle cx="70" cy="70" r={radius} fill="none" stroke="var(--surface-2)" strokeWidth="18" />
        {data.map((d, i) => {
          const length = (d.value / total) * circumference
          const gap = data.length > 1 ? 2 : 0
          const segment = (
            <circle
              key={d.name}
              cx="70"
              cy="70"
              r={radius}
              fill="none"
              stroke={colorFor(d.name, i)}
              strokeWidth="18"
              strokeDasharray={`${Math.max(0, length - gap)} ${circumference}`}
              strokeDashoffset={-offset}
            />
          )
          offset += length
          return segment
        })}
        <text
          x="70"
          y="70"
          textAnchor="middle"
          dominantBaseline="central"
          transform="rotate(90 70 70)"
          className="fill-foreground text-[22px] font-bold"
        >
          {total}
        </text>
      </svg>
      <ul className="min-w-32 space-y-1.5 text-xs">
        {data.map((d, i) => (
          <li key={d.name} className="flex items-center gap-2">
            <span
              className="size-2.5 shrink-0 rounded-sm"
              style={{ background: colorFor(d.name, i) }}
              aria-hidden="true"
            />
            <span className="flex-1 text-muted-foreground">{label(d.name)}</span>
            <span className="font-mono font-semibold tabular-nums">{d.value}</span>
          </li>
        ))}
      </ul>
    </div>
  )
}

export function BarChart({ data }: { data: ChartDatum[] }) {
  const max = Math.max(0, ...data.map((d) => d.value))
  if (max === 0) return <NoData />

  return (
    <ul className="space-y-2.5">
      {data.map((d, i) => (
        <li
          key={d.name}
          className="grid grid-cols-[minmax(0,8rem)_minmax(0,1fr)_2rem] items-center gap-3 text-xs"
        >
          <span className="truncate text-muted-foreground" title={d.name}>
            {label(d.name)}
          </span>
          <span className="h-2.5 overflow-hidden rounded-full bg-surface-2">
            <span
              className="block h-full rounded-full"
              style={{ width: `${(d.value / max) * 100}%`, background: colorFor(d.name, i) }}
            />
          </span>
          <span className="text-right font-mono font-semibold tabular-nums">{d.value}</span>
        </li>
      ))}
    </ul>
  )
}

/**
 * Line over ordered points (e.g. findings detected per day). Points are labelled below the axis and
 * every value is also in the SVG title, so the numbers can be read without the line.
 */
export function LineChart({ data, title }: { data: ChartDatum[]; title: string }) {
  const max = Math.max(0, ...data.map((d) => d.value))
  if (data.length === 0 || max === 0) return <NoData />

  const width = 320
  const height = 140
  const padX = 18
  const padTop = 14
  const padBottom = 26
  const plotH = height - padTop - padBottom
  const step = data.length > 1 ? (width - padX * 2) / (data.length - 1) : 0
  const points = data.map((d, i) => ({
    ...d,
    x: data.length > 1 ? padX + i * step : width / 2,
    y: padTop + plotH - (d.value / max) * plotH,
  }))
  const path = points
    .map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)},${p.y.toFixed(1)}`)
    .join(' ')
  const area = `${path} L${points.at(-1)?.x.toFixed(1)},${padTop + plotH} L${points[0]?.x.toFixed(1)},${padTop + plotH} Z`
  // Show at most ~7 axis labels so they never overlap.
  const every = Math.max(1, Math.ceil(points.length / 7))

  return (
    <svg viewBox={`0 0 ${width} ${height}`} className="h-44 w-full" role="img">
      <title>{`${title}: ${data.map((d) => `${d.name} ${d.value}`).join(', ')}`}</title>
      {[0, 0.5, 1].map((f) => (
        <line
          key={f}
          x1={padX}
          x2={width - padX}
          y1={padTop + plotH * f}
          y2={padTop + plotH * f}
          stroke="var(--border)"
          strokeDasharray="3 4"
          strokeWidth="0.75"
        />
      ))}
      <path d={area} fill="var(--primary)" opacity="0.12" />
      <path d={path} fill="none" stroke="var(--primary)" strokeWidth="2" strokeLinejoin="round" />
      {points.map((p, i) => (
        <g key={p.name}>
          <circle
            cx={p.x}
            cy={p.y}
            r="3"
            fill="var(--background)"
            stroke="var(--primary)"
            strokeWidth="1.5"
          />
          {i % every === 0 && (
            <text
              x={p.x}
              y={height - 8}
              textAnchor="middle"
              className="fill-muted-foreground text-[8px]"
            >
              {p.name.length > 5 ? p.name.slice(-5) : p.name}
            </text>
          )}
        </g>
      ))}
    </svg>
  )
}
