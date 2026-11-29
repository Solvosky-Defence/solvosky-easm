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
