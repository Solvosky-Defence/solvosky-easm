import { Skeleton } from '../../../components/ui/Skeleton'
import { useWatchListSummary } from '../api'
import { useWatchListTrends } from './api'
import type { TrendDays } from './api'
import { KpiCard } from './KpiCard'
import { RangeSwitch } from './RangeSwitch'
import { buildKpis } from './kpi-data'
import type { KpiAction } from './kpi-data'

/**
 * The eight AssetScope cards with a 7 / 30 / 90 day range for their trend lines. Clicking a card opens the matching
 * tab of the table (or the attack surface map), so the numbers lead straight to the assets behind them.
 */
export function KpiBoard({
  days,
  onDays,
  onAction,
}: {
  days: TrendDays
  onDays: (days: TrendDays) => void
  onAction: (action: KpiAction) => void
}) {
  const { data: summary, isLoading } = useWatchListSummary()
  const { data: trends } = useWatchListTrends(days)

  return (
    <section aria-label="AssetScope summary" className="mb-5">
      <div className="mb-3 flex items-center justify-end">
        <RangeSwitch days={days} onDays={onDays} />
      </div>

      {isLoading || !summary ? (
        <div role="status" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <span className="sr-only">Loading AssetScope summary…</span>
          {Array.from({ length: 8 }, (_, i) => (
            <Skeleton key={i} className="h-[124px] w-full" />
          ))}
        </div>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {buildKpis(summary, trends).map((kpi) => (
            <KpiCard
              key={kpi.key}
              kpi={kpi}
              days={trends?.days ?? []}
              rangeDays={days}
              onSelect={kpi.action.kind === 'none' ? undefined : () => onAction(kpi.action)}
            />
          ))}
        </div>
      )}
    </section>
  )
}
