import { ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { ChartTip, TipRow } from './ChartTip'
import { CountUp } from './CountUp'
import { percentOf } from './insight-charts'
import type { ExposedAsset } from './insights-api'
import { pageLink } from './insights-api'
import { SEVERITIES } from './severity'
import { useReveal } from './use-reveal'

const SHOWN = 5
const COLORS = [
  'var(--chart-1)',
  'var(--chart-5)',
  'var(--chart-2)',
  'var(--chart-3)',
  'var(--chart-4)',
]
const color = (i: number) => COLORS[i % COLORS.length]!
const HATCH =
  'repeating-linear-gradient(135deg, color-mix(in oklab, white 26%, transparent) 0 2px, transparent 2px 8px)'

/**
 * The hosts with the most open findings: the top host's count, overlapping hatched columns (one per host, as tall as
 * its findings) and a legend with each host's share. Hover a column or legend row for its severities; both open the
 * page of the host's worst finding.
 */
export function ExposedAssets({ assets }: { assets: ExposedAsset[] }) {
  const shown = useReveal()
  const [hover, setHover] = useState<number | null>(null)

  if (assets.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center gap-2 py-8 text-center">
        <ShieldCheck className="size-8 text-emerald" aria-hidden="true" />
        <p className="text-sm font-semibold">No exposed hosts</p>
        <p className="text-xs text-muted-foreground">No host has open findings right now.</p>
      </div>
    )
  }

  const hosts = [...assets].sort((a, b) => b.open.total - a.open.total).slice(0, SHOWN)
  const top = hosts[0]!
  const sum = hosts.reduce((s, a) => s + a.open.total, 0)
  const point = hover !== null ? hosts[hover] : undefined

  return (
    <div
      className="grid gap-5 sm:grid-cols-[minmax(0,1fr)_14rem]"
      onMouseLeave={() => setHover(null)}
    >
      <div className="min-w-0">
        <p className="font-display text-4xl font-bold leading-none tabular-nums">
          <CountUp value={top.open.total} />
        </p>
        <p className="mt-1 truncate text-[11px] text-muted-foreground">
          open findings on the most exposed host
        </p>

        <div className="relative mt-4 flex h-44 items-end">
          {hosts.map((a, i) => (
            <Link
              key={a.asset}
              to={pageLink(a.worstModuleCode, a.worstSubModuleCode)}
              onMouseEnter={() => setHover(i)}
              onFocus={() => setHover(i)}
              onBlur={() => setHover(null)}
              aria-label={`${a.asset}: ${a.open.total} open findings`}
              className="relative -ml-5 flex-1 rounded-2xl border-2 p-2 transition-[height,transform,opacity] duration-700 ease-out first:ml-0 hover:-translate-y-1 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 motion-reduce:transition-none"
              style={{
                height: shown
                  ? `${Math.max(28, Math.sqrt(a.open.total / top.open.total) * 100)}%`
                  : '0%',
                zIndex: hover === i ? 20 : i + 1,
                borderColor: color(i),
                backgroundColor: `color-mix(in oklab, ${color(i)} 78%, var(--card))`,
                backgroundImage: HATCH,
                opacity: hover !== null && hover !== i ? 0.55 : 1,
              }}
            >
              <span className="inline-block rounded-md bg-card/90 px-1.5 py-0.5 font-mono text-[10.5px] font-semibold tabular-nums text-foreground shadow-sm">
                {a.open.total}
              </span>
            </Link>
          ))}
          {point && hover !== null && (
            <ChartTip
              style={{
                left: `${((hover + 0.5) / hosts.length) * 100}%`,
                bottom: '100%',
                transform:
                  hover >= hosts.length / 2 ? 'translateX(calc(-100% - 8px))' : 'translateX(8px)',
              }}
            >
              <p className="mb-1 truncate font-mono font-semibold">{point.asset}</p>
              {SEVERITIES.map((s) => (
                <TipRow key={s.key} label={s.label} value={point.open[s.key]} color={s.color} />
              ))}
              <p className="mt-1 flex justify-between border-t border-border pt-1 font-semibold">
                <span>Total</span>
                <span className="tabular-nums">{point.open.total} open</span>
              </p>
            </ChartTip>
          )}
        </div>
      </div>

      <ol className="space-y-1 self-center">
        {hosts.map((a, i) => (
          <li key={a.asset}>
            <Link
              to={pageLink(a.worstModuleCode, a.worstSubModuleCode)}
              onMouseEnter={() => setHover(i)}
              className="flex items-center gap-2.5 rounded-lg px-2 py-1.5 transition-colors hover:bg-accent/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
              style={{ backgroundColor: hover === i ? 'var(--accent)' : undefined }}
            >
              <span
                className="size-2.5 shrink-0 rounded-full"
                style={{ backgroundColor: color(i) }}
                aria-hidden="true"
              />
              <span className="min-w-0 flex-1">
                <span
                  className="block truncate font-mono text-[11.5px] font-semibold"
                  title={a.asset}
                >
                  {a.asset}
                </span>
                <span className="block text-[10.5px] text-muted-foreground">
                  {a.open.critical} critical · {a.open.total} open
                </span>
              </span>
              <span className="font-display text-sm font-bold tabular-nums">
                {percentOf(a.open.total, sum)}%
              </span>
            </Link>
          </li>
        ))}
        {assets.length > SHOWN && (
          <li className="px-2 text-[10.5px] text-muted-foreground">
            +{assets.length - SHOWN} more hosts
          </li>
        )}
      </ol>
    </div>
  )
}
