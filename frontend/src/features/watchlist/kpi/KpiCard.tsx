import { ArrowDownRight, ArrowRight, ArrowUpRight } from 'lucide-react'
import { useState } from 'react'
import type { CSSProperties } from 'react'
import { cn } from '../../../lib/cn'
import { CountUp } from '../../dashboard/CountUp'
import { GlowGauge } from './GlowGauge'
import type { Kpi } from './kpi-data'
import { deltaText } from './kpi-data'
import { Sparkline } from './Sparkline'

const DELTA_ICON = { up: ArrowUpRight, down: ArrowDownRight, flat: ArrowRight }

/**
 * One AssetScope card: speedometer gauge, counting number, change over the chosen range and a hoverable trend line.
 * Hovering replays the gauge (needle sweeps to the end and settles back), lights the card's glow and runs a light
 * shine across it. Clickable cards open their tab or the map and work with the keyboard.
 */
export function KpiCard({
  kpi,
  days,
  rangeDays,
  onSelect,
}: {
  kpi: Kpi
  days: string[]
  rangeDays: number
  onSelect?: () => void
}) {
  const [replay, setReplay] = useState(0)
  const delta = deltaText(kpi.series, rangeDays)
  const Arrow = DELTA_ICON[delta.direction]
  const style = { '--kpi': kpi.color } as CSSProperties

  const body = (
    <>
      <span className="kpi-glow" aria-hidden="true" />
      <span className="kpi-shine" aria-hidden="true" />
      <div className="relative flex items-start justify-between gap-2">
        <p className="min-w-0 truncate text-[11px] font-semibold uppercase tracking-[0.12em] text-muted-foreground">
          {kpi.label}
        </p>
        {kpi.series.length > 1 && (
          <span
            className={cn(
              'inline-flex shrink-0 items-center gap-0.5 rounded-full border border-border bg-surface/60 px-2 py-0.5 text-[10.5px] font-semibold',
              delta.direction === 'flat' ? 'text-muted-foreground' : 'text-foreground',
            )}
          >
            <Arrow className="size-3" style={{ color: kpi.color }} aria-hidden="true" />
            {delta.text}
          </span>
        )}
      </div>
      <div className="relative mt-1 grid grid-cols-[132px_minmax(0,1fr)] items-end gap-3">
        <GlowGauge percent={kpi.percent} color={kpi.color} label={kpi.ringLabel} replay={replay} />
        <div className="min-w-0 pb-1">
          <p className="font-display text-[32px] font-bold leading-none tabular-nums">
            {kpi.display ?? <CountUp value={kpi.value} />}
          </p>
          <div className="mt-3">
            <Sparkline series={kpi.series} days={days} color={kpi.color} label={kpi.label} />
          </div>
        </div>
      </div>
      <p className="relative mt-2 truncate border-t border-border/70 pt-2 text-[11.5px] text-muted-foreground">
        {kpi.detail}
      </p>
    </>
  )

  const shell = 'kpi-card panel group relative block w-full overflow-hidden p-4 text-left'
  const replayGauge = () => setReplay((r) => r + 1)

  return onSelect ? (
    <button
      type="button"
      onClick={onSelect}
      onMouseEnter={replayGauge}
      onFocus={replayGauge}
      aria-label={`${kpi.label}: ${kpi.display ?? kpi.value.toLocaleString('en-IN')}. ${kpi.detail}`}
      className={cn(
        shell,
        'focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
      )}
      style={style}
    >
      {body}
    </button>
  ) : (
    <div className={shell} style={style} onMouseEnter={replayGauge}>
      {body}
    </div>
  )
}
